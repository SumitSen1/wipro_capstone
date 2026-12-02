import { useCallback, useEffect, useState } from 'react';
import { Link, useNavigate, useParams } from 'react-router-dom';
import { useAuth } from '../auth/AuthContext';
import { EmptyState, formatDateTime, InlineError, LoadingState, PageHeading, StatusBadge } from '../components/Ui';
import { getApiErrorMessage } from '../services/api';
import * as attendanceService from '../services/attendanceService';
import * as bookingsService from '../services/bookingsService';
import * as categoriesService from '../services/categoriesService';
import * as eventsService from '../services/eventsService';
import * as notificationsService from '../services/notificationsService';

function PublicHeader() {
  const { user } = useAuth();
  return (
    <header className="border-b border-slate-200 bg-white">
      <div className="mx-auto flex min-h-16 max-w-7xl items-center justify-between gap-3 px-4 sm:px-6">
        <Link to="/" className="font-bold text-indigo-700">Event Management</Link>
        {user ? (
          <Link to="/dashboard" className="text-sm font-semibold text-indigo-700 hover:underline">My workspace</Link>
        ) : (
          <div className="flex items-center gap-3 text-sm">
            <Link to="/login" className="font-semibold text-indigo-700 hover:underline">Sign in</Link>
            <Link to="/register" className="rounded-lg bg-indigo-600 px-3 py-2 font-semibold text-white">Register</Link>
          </div>
        )}
      </div>
    </header>
  );
}

const bookingStatusNames = ['Confirmed', 'Waitlisted', 'Cancelled'];
const notificationTypeNames = [
  'General',
  'Booking confirmed',
  'Booking cancelled',
  'Waitlist promoted',
  'Event reminder (24 hours)',
  'Event reminder (1 hour)',
  'Event cancelled',
  'Joined waitlist',
  'Event at capacity',
];

function EventCard({ event }) {
  return (
    <article className="flex flex-col rounded-xl border border-slate-200 bg-white p-5 shadow-sm">
      <div className="flex items-start justify-between gap-3">
        <div>
          <p className="text-xs font-semibold uppercase tracking-wide text-indigo-600">{event.categoryName}</p>
          <h2 className="mt-1 text-lg font-bold">{event.title}</h2>
        </div>
        <StatusBadge>{event.statusName}</StatusBadge>
      </div>
      <p className="mt-3 line-clamp-3 flex-1 text-sm text-slate-600">{event.description}</p>
      <dl className="mt-4 space-y-1 text-sm text-slate-600">
        <div><dt className="inline font-medium text-slate-800">When: </dt><dd className="inline">{formatDateTime(event.startDate)}</dd></div>
        <div><dt className="inline font-medium text-slate-800">Where: </dt><dd className="inline">{event.location}</dd></div>
        <div><dt className="inline font-medium text-slate-800">Seats left: </dt><dd className="inline">{event.availableSeats}</dd></div>
      </dl>
      <Link to={`/events/${event.id}`} className="mt-5 inline-flex justify-center rounded-lg border border-indigo-200 px-4 py-2 text-sm font-semibold text-indigo-700 hover:bg-indigo-50">
        View event
      </Link>
    </article>
  );
}

export function EventListPage() {
  const [categories, setCategories] = useState([]);
  const [categoryError, setCategoryError] = useState('');
  const [result, setResult] = useState(null);
  const [filters, setFilters] = useState({ search: '', categoryId: '' });
  const [applied, setApplied] = useState({ search: '', categoryId: '' });
  const [page, setPage] = useState(1);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState('');

  useEffect(() => {
    categoriesService.getCategories().then(setCategories).catch((requestError) => {
      setCategoryError(getApiErrorMessage(requestError, 'Could not load event categories.'));
    });
  }, []);

  useEffect(() => {
    let active = true;
    setLoading(true);
    setError('');
    const params = { pageNumber: page, pageSize: 12 };
    if (applied.search.trim()) params.search = applied.search.trim();
    if (applied.categoryId) params.categoryId = applied.categoryId;

    eventsService.getEvents(params)
      .then((data) => { if (active) setResult(data); })
      .catch((requestError) => { if (active) setError(getApiErrorMessage(requestError, 'Could not load events.')); })
      .finally(() => { if (active) setLoading(false); });
    return () => { active = false; };
  }, [applied, page]);

  const submitFilters = (event) => {
    event.preventDefault();
    setPage(1);
    setApplied(filters);
  };

  return (
    <div className="min-h-screen bg-slate-50">
      <PublicHeader />
      <main className="mx-auto max-w-7xl px-4 py-8 sm:px-6">
        <PageHeading title="Browse events" description="Explore published events and book a place." />
        <InlineError>{categoryError}</InlineError>
        <form onSubmit={submitFilters} className="mb-6 flex flex-wrap gap-3 rounded-xl border border-slate-200 bg-white p-4">
          <label className="min-w-52 flex-1 text-sm font-medium text-slate-700">
            Search events
            <input
              value={filters.search}
              onChange={(event) => setFilters({ ...filters, search: event.target.value })}
              className="mt-1 w-full rounded-lg border border-slate-300 px-3 py-2"
              placeholder="Title, description, or location"
            />
          </label>
          <label className="min-w-48 text-sm font-medium text-slate-700">
            Category
            <select
              value={filters.categoryId}
              onChange={(event) => setFilters({ ...filters, categoryId: event.target.value })}
              className="mt-1 w-full rounded-lg border border-slate-300 bg-white px-3 py-2"
            >
              <option value="">All categories</option>
              {categories.map((category) => <option key={category.id} value={category.id}>{category.name}</option>)}
            </select>
          </label>
          <button type="submit" className="self-end rounded-lg bg-indigo-600 px-4 py-2 font-semibold text-white hover:bg-indigo-700">Search</button>
        </form>

        <InlineError>{error}</InlineError>
        {loading ? <LoadingState label="Loading events…" /> : result?.items?.length ? (
          <>
            <div className="grid gap-4 sm:grid-cols-2 lg:grid-cols-3">
              {result.items.map((event) => <EventCard key={event.id} event={event} />)}
            </div>
            <div className="mt-6 flex items-center justify-between">
              <p className="text-sm text-slate-500">{result.totalCount} event{result.totalCount === 1 ? '' : 's'} found</p>
              <div className="flex gap-2">
                <button disabled={!result.hasPreviousPage} onClick={() => setPage((value) => value - 1)} className="rounded-lg border border-slate-300 px-3 py-2 text-sm disabled:opacity-40">Previous</button>
                <span className="px-2 py-2 text-sm text-slate-600">{result.pageNumber} / {Math.max(result.totalPages, 1)}</span>
                <button disabled={!result.hasNextPage} onClick={() => setPage((value) => value + 1)} className="rounded-lg border border-slate-300 px-3 py-2 text-sm disabled:opacity-40">Next</button>
              </div>
            </div>
          </>
        ) : !error ? <EmptyState>No published events match your search yet.</EmptyState> : null}
      </main>
    </div>
  );
}

export function EventDetailPage() {
  const { eventId } = useParams();
  const { user } = useAuth();
  const navigate = useNavigate();
  const [event, setEvent] = useState(null);
  const [loading, setLoading] = useState(true);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState('');
  const [message, setMessage] = useState('');

  const loadEvent = useCallback(async () => {
    setLoading(true);
    setError('');
    try {
      setEvent(await eventsService.getEvent(eventId));
    } catch (requestError) {
      setError(getApiErrorMessage(requestError, 'Could not load this event.'));
    } finally {
      setLoading(false);
    }
  }, [eventId]);

  useEffect(() => { loadEvent(); }, [loadEvent]);

  const book = async () => {
    if (!user) {
      navigate('/login', { state: { from: { pathname: `/events/${eventId}` } } });
      return;
    }
    setBusy(true);
    setError('');
    setMessage('');
    try {
      const response = await bookingsService.createBooking(Number(eventId));
      setMessage(response.message);
      await loadEvent();
    } catch (requestError) {
      setError(getApiErrorMessage(requestError, 'Could not book this event.'));
    } finally {
      setBusy(false);
    }
  };

  const cancel = async () => {
    setBusy(true);
    setError('');
    setMessage('');
    try {
      await bookingsService.cancelBooking(event.currentUserBookingId);
      setMessage('Your booking has been cancelled.');
      await loadEvent();
    } catch (requestError) {
      setError(getApiErrorMessage(requestError, 'Could not cancel this booking.'));
    } finally {
      setBusy(false);
    }
  };

  return (
    <div className="min-h-screen bg-slate-50">
      <PublicHeader />
      <main className="mx-auto max-w-4xl px-4 py-8 sm:px-6">
        <Link to="/" className="text-sm font-semibold text-indigo-700 hover:underline">← Browse events</Link>
        {loading ? <LoadingState label="Loading event details…" /> : error && !event ? <div className="mt-5"><InlineError>{error}</InlineError></div> : event && (
          <article className="mt-5 rounded-2xl border border-slate-200 bg-white p-6 shadow-sm sm:p-8">
            <div className="flex flex-wrap items-start justify-between gap-4">
              <div>
                <p className="text-sm font-semibold text-indigo-600">{event.categoryName}</p>
                <h1 className="mt-1 text-3xl font-bold">{event.title}</h1>
              </div>
              <StatusBadge>{event.statusName}</StatusBadge>
            </div>
            <p className="mt-5 whitespace-pre-line text-slate-700">{event.description}</p>
            <dl className="mt-6 grid gap-4 border-y border-slate-100 py-5 sm:grid-cols-2">
              <div><dt className="text-xs font-semibold uppercase text-slate-500">Starts</dt><dd className="mt-1">{formatDateTime(event.startDate)}</dd></div>
              <div><dt className="text-xs font-semibold uppercase text-slate-500">Ends</dt><dd className="mt-1">{formatDateTime(event.endDate)}</dd></div>
              <div><dt className="text-xs font-semibold uppercase text-slate-500">Location</dt><dd className="mt-1">{event.location}</dd></div>
              <div><dt className="text-xs font-semibold uppercase text-slate-500">Organiser</dt><dd className="mt-1">{event.organiserName}</dd></div>
              <div><dt className="text-xs font-semibold uppercase text-slate-500">Availability</dt><dd className="mt-1">{event.availableSeats} of {event.capacity} seats available</dd></div>
              <div><dt className="text-xs font-semibold uppercase text-slate-500">Waitlist</dt><dd className="mt-1">{event.waitlistCount} participant{event.waitlistCount === 1 ? '' : 's'}</dd></div>
            </dl>
            <div className="mt-5 space-y-3">
              <InlineError>{error}</InlineError>
              {message && <p role="status" className="rounded-lg bg-emerald-50 px-4 py-3 text-sm text-emerald-800">{message}</p>}
              {user?.roles.includes('Participant') && event.isCurrentUserBooked ? (
                <div className="flex flex-wrap items-center gap-3">
                  <p className="text-sm text-slate-700">Your booking: <StatusBadge>{bookingStatusNames[event.currentUserBookingStatus] || 'Unknown'}</StatusBadge></p>
                  <button disabled={busy} onClick={cancel} className="rounded-lg border border-rose-300 px-4 py-2 text-sm font-semibold text-rose-700 disabled:opacity-50">Cancel booking</button>
                </div>
              ) : user?.roles.includes('Participant') ? (
                <button disabled={busy || !event.isRegistrationOpen} onClick={book} className="rounded-lg bg-indigo-600 px-5 py-2.5 font-semibold text-white hover:bg-indigo-700 disabled:cursor-not-allowed disabled:opacity-50">
                  {busy ? 'Please wait…' : event.availableSeats > 0 ? 'Book event' : 'Join waitlist'}
                </button>
              ) : !user ? (
                <button onClick={book} className="rounded-lg bg-indigo-600 px-5 py-2.5 font-semibold text-white hover:bg-indigo-700">Sign in to book</button>
              ) : null}
            </div>
          </article>
        )}
      </main>
    </div>
  );
}

export function BookingHistoryPage() {
  const [bookings, setBookings] = useState([]);
  const [loading, setLoading] = useState(true);
  const [busyId, setBusyId] = useState(null);
  const [error, setError] = useState('');

  const load = useCallback(async () => {
    setLoading(true);
    setError('');
    try {
      setBookings(await bookingsService.getMyBookings());
    } catch (requestError) {
      setError(getApiErrorMessage(requestError, 'Could not load your bookings.'));
    } finally {
      setLoading(false);
    }
  }, []);

  useEffect(() => { load(); }, [load]);

  const cancel = async (id) => {
    setBusyId(id);
    setError('');
    try {
      await bookingsService.cancelBooking(id);
      await load();
    } catch (requestError) {
      setError(getApiErrorMessage(requestError, 'Could not cancel this booking.'));
    } finally {
      setBusyId(null);
    }
  };

  return (
    <section>
      <PageHeading title="My bookings" description="Confirmed bookings and waitlisted events are shown here." />
      <InlineError>{error}</InlineError>
      {loading ? <LoadingState label="Loading bookings…" /> : bookings.length ? (
        <div className="space-y-3">
          {bookings.map((booking) => (
            <article key={booking.id} className="flex flex-wrap items-center justify-between gap-4 rounded-xl border border-slate-200 bg-white p-5">
              <div>
                <Link to={`/events/${booking.eventId}`} className="font-semibold text-indigo-700 hover:underline">{booking.eventTitle}</Link>
                <p className="mt-1 text-sm text-slate-600">{booking.eventCategoryName} · {formatDateTime(booking.eventStartDate)} · {booking.eventLocation}</p>
                <p className="mt-1 text-xs text-slate-500">Booked {formatDateTime(booking.bookingDate)}</p>
              </div>
              <div className="flex items-center gap-3">
                <StatusBadge>{booking.statusName}</StatusBadge>
                {booking.isEventCancelled && <StatusBadge>Event Cancelled</StatusBadge>}
                {booking.statusName !== 'Cancelled' && (
                  <button disabled={busyId === booking.id} onClick={() => cancel(booking.id)} className="rounded-lg border border-rose-300 px-3 py-2 text-sm font-semibold text-rose-700 disabled:opacity-50">
                    {busyId === booking.id ? 'Cancelling…' : 'Cancel'}
                  </button>
                )}
              </div>
            </article>
          ))}
        </div>
      ) : !error ? <EmptyState>You have no bookings yet. <Link className="font-semibold text-indigo-700 hover:underline" to="/">Browse events</Link></EmptyState> : null}
    </section>
  );
}

export function NotificationsPage() {
  const [notifications, setNotifications] = useState([]);
  const [unreadCount, setUnreadCount] = useState(0);
  const [loading, setLoading] = useState(true);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState('');

  const load = useCallback(async () => {
    setLoading(true);
    setError('');
    try {
      const [items, unread] = await Promise.all([
        notificationsService.getNotifications(),
        notificationsService.getUnreadCount(),
      ]);
      setNotifications(items);
      setUnreadCount(unread.count);
    } catch (requestError) {
      setError(getApiErrorMessage(requestError, 'Could not load notifications.'));
    } finally {
      setLoading(false);
    }
  }, []);

  useEffect(() => { load(); }, [load]);

  const markRead = async (id) => {
    setBusy(true);
    setError('');
    try {
      await notificationsService.markNotificationRead(id);
      setNotifications((items) => items.map((item) => item.id === id ? { ...item, isRead: true } : item));
      setUnreadCount((count) => Math.max(0, count - 1));
    } catch (requestError) {
      setError(getApiErrorMessage(requestError, 'Could not update this notification.'));
    } finally {
      setBusy(false);
    }
  };

  const markAllRead = async () => {
    setBusy(true);
    setError('');
    try {
      await notificationsService.markAllNotificationsRead();
      setNotifications((items) => items.map((item) => ({ ...item, isRead: true })));
      setUnreadCount(0);
    } catch (requestError) {
      setError(getApiErrorMessage(requestError, 'Could not mark notifications as read.'));
    } finally {
      setBusy(false);
    }
  };

  return (
    <section>
      <PageHeading
        title="Notifications"
        description={`${unreadCount} unread notification${unreadCount === 1 ? '' : 's'}.`}
        actions={unreadCount > 0 && <button disabled={busy} onClick={markAllRead} className="rounded-lg border border-slate-300 px-3 py-2 text-sm font-semibold disabled:opacity-50">Mark all read</button>}
      />
      <InlineError>{error}</InlineError>
      {loading ? <LoadingState label="Loading notifications…" /> : notifications.length ? (
        <div className="space-y-3">
          {notifications.map((item) => (
            <article key={item.id} className={`rounded-xl border p-5 ${item.isRead ? 'border-slate-200 bg-white' : 'border-indigo-200 bg-indigo-50/50'}`}>
              <div className="flex flex-wrap items-start justify-between gap-3">
                <div>
                  <p className="font-semibold">{notificationTypeNames[item.type] || 'Notification'}</p>
                  <p className="mt-1 text-sm text-slate-700">{item.message}</p>
                  <p className="mt-2 text-xs text-slate-500">{formatDateTime(item.createdAt)}</p>
                </div>
                {!item.isRead && <button disabled={busy} onClick={() => markRead(item.id)} className="text-sm font-semibold text-indigo-700 hover:underline disabled:opacity-50">Mark read</button>}
              </div>
            </article>
          ))}
        </div>
      ) : !error ? <EmptyState>You have no notifications.</EmptyState> : null}
    </section>
  );
}

export function AttendanceHistoryPage() {
  const [records, setRecords] = useState([]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState('');

  useEffect(() => {
    attendanceService.getMyAttendance()
      .then(setRecords)
      .catch((requestError) => setError(getApiErrorMessage(requestError, 'Could not load attendance history.')))
      .finally(() => setLoading(false));
  }, []);

  return (
    <section>
      <PageHeading title="Attendance history" description="Attendance records for events you have booked." />
      <InlineError>{error}</InlineError>
      {loading ? <LoadingState label="Loading attendance history…" /> : records.length ? (
        <div className="overflow-x-auto rounded-xl border border-slate-200 bg-white">
          <table className="w-full min-w-[600px] text-left text-sm">
            <thead className="bg-slate-50 text-xs uppercase text-slate-500">
              <tr><th className="px-4 py-3">Event</th><th className="px-4 py-3">Booking</th><th className="px-4 py-3">Status</th><th className="px-4 py-3">Marked</th></tr>
            </thead>
            <tbody className="divide-y divide-slate-100">
              {records.map((record) => (
                <tr key={record.bookingId}>
                  <td className="px-4 py-3 font-medium">{record.eventTitle}</td>
                  <td className="px-4 py-3">#{record.bookingId}</td>
                  <td className="px-4 py-3"><StatusBadge>{record.isEventCancelled ? 'Event Cancelled' : record.markedAt ? (record.isPresent ? 'Present' : 'Absent') : 'Not Marked'}</StatusBadge></td>
                  <td className="px-4 py-3 text-slate-600">{record.markedAt ? formatDateTime(record.markedAt) : 'Not marked'}</td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      ) : !error ? <EmptyState>No attendance history is available yet.</EmptyState> : null}
    </section>
  );
}
