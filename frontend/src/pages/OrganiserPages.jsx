import { useCallback, useEffect, useState } from 'react';
import { Link, useNavigate, useParams } from 'react-router-dom';
import { useAuth } from '../auth/AuthContext';
import { EmptyState, formatDateTime, InlineError, LoadingState, PageHeading, StatusBadge } from '../components/Ui';
import { getApiErrorMessage } from '../services/api';
import * as adminService from '../services/adminService';
import * as attendanceService from '../services/attendanceService';
import * as bookingsService from '../services/bookingsService';
import * as categoriesService from '../services/categoriesService';
import * as eventsService from '../services/eventsService';
import * as reportsService from '../services/reportsService';

const eventStatuses = ['Draft', 'Published', 'Cancelled', 'Completed'];

async function getAllEventsForAdmin() {
  const results = await Promise.all(eventStatuses.map(async (status) => {
    const firstPage = await eventsService.getEvents({ status, pageNumber: 1, pageSize: 50 });
    const items = [...firstPage.items];
    for (let pageNumber = 2; pageNumber <= firstPage.totalPages; pageNumber += 1) {
      const page = await eventsService.getEvents({ status, pageNumber, pageSize: 50 });
      items.push(...page.items);
    }
    return items;
  }));
  return results.flat().sort((a, b) => new Date(a.startDate) - new Date(b.startDate));
}

export function OrganiserDashboardPage() {
  const { user } = useAuth();
  const [events, setEvents] = useState([]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState('');

  useEffect(() => {
    eventsService.getEvents({ organiserId: user.id, pageNumber: 1, pageSize: 50 })
      .then((result) => setEvents(result.items))
      .catch((requestError) => setError(getApiErrorMessage(requestError, 'Could not load your events.')))
      .finally(() => setLoading(false));
  }, [user.id]);

  const upcoming = events.filter((event) => new Date(event.startDate) > new Date());
  const confirmed = events.reduce((total, event) => total + event.confirmedBookingsCount, 0);

  return (
    <section>
      <PageHeading
        title="Organiser dashboard"
        description="Overview of events assigned to your account."
        actions={<Link to="/organiser/events/new" className="rounded-lg bg-indigo-600 px-4 py-2 text-sm font-semibold text-white hover:bg-indigo-700">Create event</Link>}
      />
      <InlineError>{error}</InlineError>
      {loading ? <LoadingState label="Loading organiser dashboard…" /> : (
        <>
          <div className="grid gap-4 sm:grid-cols-3">
            {[
              ['Your events', events.length],
              ['Upcoming events', upcoming.length],
              ['Confirmed bookings', confirmed],
            ].map(([label, count]) => (
              <article key={label} className="rounded-xl border border-slate-200 bg-white p-5">
                <p className="text-sm text-slate-500">{label}</p>
                <p className="mt-2 text-3xl font-bold">{count}</p>
              </article>
            ))}
          </div>
          <div className="mt-6 flex items-center justify-between">
            <h2 className="text-lg font-bold">Upcoming events</h2>
            <Link to="/organiser/events" className="text-sm font-semibold text-indigo-700 hover:underline">Manage events</Link>
          </div>
          {upcoming.length ? (
            <div className="mt-3 space-y-3">
              {upcoming.slice(0, 5).map((event) => (
                <article key={event.id} className="flex flex-wrap items-center justify-between gap-3 rounded-xl border border-slate-200 bg-white p-4">
                  <div>
                    <p className="font-semibold">{event.title}</p>
                    <p className="mt-1 text-sm text-slate-600">{formatDateTime(event.startDate)} · {event.location}</p>
                  </div>
                  <StatusBadge>{event.statusName}</StatusBadge>
                </article>
              ))}
            </div>
          ) : !error ? <div className="mt-3"><EmptyState>No upcoming events are assigned to you.</EmptyState></div> : null}
        </>
      )}
    </section>
  );
}

export function ManageEventsPage() {
  const { user } = useAuth();
  const isAdmin = user.roles.includes('SuperAdmin');
  const navigate = useNavigate();
  const [events, setEvents] = useState([]);
  const [loading, setLoading] = useState(true);
  const [busyId, setBusyId] = useState(null);
  const [error, setError] = useState('');
  const [message, setMessage] = useState('');

  const load = useCallback(async () => {
    setLoading(true);
    setError('');
    try {
      if (isAdmin) {
        setEvents(await getAllEventsForAdmin());
      } else {
        const result = await eventsService.getEvents({ organiserId: user.id, pageNumber: 1, pageSize: 50 });
        setEvents(result.items);
      }
    } catch (requestError) {
      setError(getApiErrorMessage(requestError, 'Could not load events.'));
    } finally {
      setLoading(false);
    }
  }, [isAdmin, user.id]);

  useEffect(() => { load(); }, [load]);

  const perform = async (id, action, successMessage) => {
    setBusyId(id);
    setError('');
    setMessage('');
    try {
      await action(id);
      setMessage(successMessage);
      await load();
    } catch (requestError) {
      setError(getApiErrorMessage(requestError, 'The event could not be updated.'));
    } finally {
      setBusyId(null);
    }
  };

  return (
    <section>
      <PageHeading
        title="Manage events"
        description={isAdmin ? 'Review events across all event statuses.' : 'Create and manage events owned by your account.'}
        actions={<Link to="/organiser/events/new" className="rounded-lg bg-indigo-600 px-4 py-2 text-sm font-semibold text-white hover:bg-indigo-700">Create event</Link>}
      />
      <InlineError>{error}</InlineError>
      {message && <p role="status" className="mb-4 rounded-lg bg-emerald-50 px-4 py-3 text-sm text-emerald-800">{message}</p>}
      {loading ? <LoadingState label="Loading events…" /> : events.length ? (
        <div className="space-y-3">
          {events.map((event) => (
            <article key={event.id} className="flex flex-wrap items-center justify-between gap-4 rounded-xl border border-slate-200 bg-white p-5">
              <div className="min-w-56 flex-1">
                <div className="flex flex-wrap items-center gap-2">
                  <h2 className="font-semibold">{event.title}</h2>
                  <StatusBadge>{event.statusName}</StatusBadge>
                </div>
                <p className="mt-1 text-sm text-slate-600">{event.categoryName} · {formatDateTime(event.startDate)} · {event.location}</p>
                <p className="mt-1 text-xs text-slate-500">{event.confirmedBookingsCount} confirmed · {event.waitlistCount} waitlisted</p>
              </div>
              <div className="flex flex-wrap gap-2">
                <Link to={`/organiser/events/${event.id}/attendance`} className="rounded-lg border border-slate-300 px-3 py-2 text-sm font-semibold hover:bg-slate-50">Bookings & attendance</Link>
                <button onClick={() => navigate(`/organiser/events/${event.id}/edit`)} className="rounded-lg border border-slate-300 px-3 py-2 text-sm font-semibold hover:bg-slate-50">Edit</button>
                {event.statusName === 'Draft' && (
                  <button disabled={busyId === event.id} onClick={() => perform(event.id, eventsService.publishEvent, 'Event published.')} className="rounded-lg bg-indigo-600 px-3 py-2 text-sm font-semibold text-white disabled:opacity-50">Publish</button>
                )}
                {event.statusName !== 'Cancelled' && event.statusName !== 'Completed' && (
                  <button disabled={busyId === event.id} onClick={() => perform(event.id, eventsService.cancelEvent, 'Event cancelled.')} className="rounded-lg border border-rose-300 px-3 py-2 text-sm font-semibold text-rose-700 disabled:opacity-50">Cancel</button>
                )}
                {event.confirmedBookingsCount === 0 && (
                  <button disabled={busyId === event.id} onClick={() => perform(event.id, eventsService.deleteEvent, 'Event deleted.')} className="rounded-lg border border-rose-300 px-3 py-2 text-sm font-semibold text-rose-700 disabled:opacity-50">Delete</button>
                )}
              </div>
            </article>
          ))}
        </div>
      ) : !error ? <EmptyState>No events are available to manage.</EmptyState> : null}
    </section>
  );
}

const toLocalDateTime = (value) => {
  if (!value) return '';
  const date = new Date(value);
  return new Date(date.getTime() - date.getTimezoneOffset() * 60000).toISOString().slice(0, 16);
};

export function EventFormPage() {
  const { eventId } = useParams();
  const editing = Boolean(eventId);
  const navigate = useNavigate();
  const [categories, setCategories] = useState([]);
  const [form, setForm] = useState({
    title: '', description: '', categoryId: '', startDate: '', endDate: '', location: '', capacity: '1',
  });
  const [loading, setLoading] = useState(editing);
  const [submitting, setSubmitting] = useState(false);
  const [error, setError] = useState('');

  useEffect(() => {
    let active = true;
    Promise.all([
      categoriesService.getCategories(),
      editing ? eventsService.getEvent(eventId) : Promise.resolve(null),
    ])
      .then(([availableCategories, event]) => {
        if (!active) return;
        setCategories(availableCategories);
        if (event) {
          setForm({
            title: event.title,
            description: event.description,
            categoryId: String(event.categoryId),
            startDate: toLocalDateTime(event.startDate),
            endDate: toLocalDateTime(event.endDate),
            location: event.location,
            capacity: String(event.capacity),
          });
        }
      })
      .catch((requestError) => { if (active) setError(getApiErrorMessage(requestError, 'Could not load event form data.')); })
      .finally(() => { if (active) setLoading(false); });
    return () => { active = false; };
  }, [editing, eventId]);

  const update = (key) => (event) => setForm((current) => ({ ...current, [key]: event.target.value }));
  const submit = async (event) => {
    event.preventDefault();
    setSubmitting(true);
    setError('');
    try {
      const dto = {
        ...form,
        categoryId: Number(form.categoryId),
        capacity: Number(form.capacity),
        startDate: new Date(form.startDate).toISOString(),
        endDate: new Date(form.endDate).toISOString(),
      };
      if (editing) await eventsService.updateEvent(eventId, dto);
      else await eventsService.createEvent(dto);
      navigate('/organiser/events', { replace: true });
    } catch (requestError) {
      setError(getApiErrorMessage(requestError, 'Could not save this event.'));
    } finally {
      setSubmitting(false);
    }
  };

  if (loading) return <LoadingState label="Loading event form…" />;
  return (
    <section className="mx-auto max-w-3xl">
      <PageHeading title={editing ? 'Edit event' : 'Create event'} description={editing ? 'Update the event details.' : 'New events are saved as drafts and can be published from event management.'} />
      <InlineError>{error}</InlineError>
      <form onSubmit={submit} className="mt-5 space-y-4 rounded-xl border border-slate-200 bg-white p-5 sm:p-7">
        <label className="block text-sm font-medium">Title<input required minLength="3" maxLength="200" value={form.title} onChange={update('title')} className="mt-1 w-full rounded-lg border border-slate-300 px-3 py-2" /></label>
        <label className="block text-sm font-medium">Description<textarea required minLength="10" maxLength="4000" rows="5" value={form.description} onChange={update('description')} className="mt-1 w-full rounded-lg border border-slate-300 px-3 py-2" /></label>
        <label className="block text-sm font-medium">Category<select required value={form.categoryId} onChange={update('categoryId')} className="mt-1 w-full rounded-lg border border-slate-300 bg-white px-3 py-2"><option value="">Select a category</option>{categories.map((category) => <option key={category.id} value={category.id}>{category.name}</option>)}</select></label>
        {categories.length === 0 && <p className="text-sm text-amber-800">No categories are available. Ask a Super Admin to create a category before adding events.</p>}
        <div className="grid gap-4 sm:grid-cols-2">
          <label className="block text-sm font-medium">Starts<input required type="datetime-local" value={form.startDate} onChange={update('startDate')} className="mt-1 w-full rounded-lg border border-slate-300 px-3 py-2" /></label>
          <label className="block text-sm font-medium">Ends<input required type="datetime-local" value={form.endDate} onChange={update('endDate')} className="mt-1 w-full rounded-lg border border-slate-300 px-3 py-2" /></label>
        </div>
        <div className="grid gap-4 sm:grid-cols-2">
          <label className="block text-sm font-medium">Location<input required minLength="3" maxLength="250" value={form.location} onChange={update('location')} className="mt-1 w-full rounded-lg border border-slate-300 px-3 py-2" /></label>
          <label className="block text-sm font-medium">Capacity<input required type="number" min="1" max="100000" value={form.capacity} onChange={update('capacity')} className="mt-1 w-full rounded-lg border border-slate-300 px-3 py-2" /></label>
        </div>
        <div className="flex gap-3 pt-2">
          <button type="submit" disabled={submitting || categories.length === 0} className="rounded-lg bg-indigo-600 px-4 py-2.5 font-semibold text-white disabled:opacity-50">{submitting ? 'Saving…' : 'Save event'}</button>
          <Link to="/organiser/events" className="rounded-lg border border-slate-300 px-4 py-2.5 font-semibold">Cancel</Link>
        </div>
      </form>
    </section>
  );
}

function BookingRosterContent({ eventId, onBookingsChanged }) {
  const [bookings, setBookings] = useState([]);
  const [loading, setLoading] = useState(true);
  const [busyId, setBusyId] = useState(null);
  const [error, setError] = useState('');
  const [message, setMessage] = useState('');

  const load = useCallback(async () => {
    setLoading(true);
    setError('');
    try {
      setBookings(await bookingsService.getEventBookings(eventId));
    } catch (requestError) {
      setError(getApiErrorMessage(requestError, 'Could not load this event booking roster.'));
    } finally {
      setLoading(false);
    }
  }, [eventId]);

  useEffect(() => { load(); }, [load]);

  const cancelBooking = async (booking) => {
    if (!window.confirm(`Cancel ${booking.userName}'s ${booking.statusName.toLowerCase()} booking?`)) return;

    setBusyId(booking.id);
    setError('');
    setMessage('');
    try {
      await bookingsService.cancelBooking(booking.id);
      setMessage('Booking cancelled. If confirmed capacity was released, the next eligible participant may have been promoted.');
      onBookingsChanged();
      await load();
    } catch (requestError) {
      setError(getApiErrorMessage(requestError, 'Could not cancel this booking.'));
    } finally {
      setBusyId(null);
    }
  };

  return (
    <section className="mb-8">
      <PageHeading title="Booking roster" description="Confirmed bookings and waitlisted participants for this event." />
      <InlineError>{error}</InlineError>
      {message && <p role="status" className="mb-4 rounded-lg bg-emerald-50 px-4 py-3 text-sm text-emerald-800">{message}</p>}
      {loading ? <LoadingState label="Loading booking roster…" /> : bookings.length ? (
        <div className="overflow-x-auto rounded-xl border border-slate-200 bg-white">
          <table className="w-full min-w-[760px] text-left text-sm">
            <thead className="bg-slate-50 text-xs uppercase text-slate-500">
              <tr>
                <th className="px-4 py-3">Participant</th>
                <th className="px-4 py-3">Email</th>
                <th className="px-4 py-3">Booked</th>
                <th className="px-4 py-3">Status</th>
                <th className="px-4 py-3">Actions</th>
              </tr>
            </thead>
            <tbody className="divide-y divide-slate-100">
              {bookings.map((booking) => (
                <tr key={booking.id}>
                  <td className="px-4 py-3 font-medium">{booking.userName}</td>
                  <td className="px-4 py-3 text-slate-600">{booking.userEmail}</td>
                  <td className="px-4 py-3 text-slate-600">{formatDateTime(booking.bookingDate)}</td>
                  <td className="px-4 py-3"><StatusBadge>{booking.statusName}</StatusBadge></td>
                  <td className="px-4 py-3">
                    {booking.statusName === 'Confirmed' || booking.statusName === 'Waitlisted' ? (
                      <button
                        type="button"
                        disabled={busyId === booking.id}
                        onClick={() => cancelBooking(booking)}
                        className="rounded-md border border-rose-300 px-2.5 py-1.5 text-xs font-semibold text-rose-800 disabled:opacity-40"
                      >
                        {busyId === booking.id ? 'Cancelling…' : 'Cancel booking'}
                      </button>
                    ) : <span className="text-slate-400">—</span>}
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      ) : !error ? <EmptyState>No bookings or waitlist entries are available for this event.</EmptyState> : null}
      {!loading && error && (
        <button type="button" onClick={load} className="mt-3 text-sm font-semibold text-indigo-700 hover:underline">Retry</button>
      )}
    </section>
  );
}

function AttendanceReportContent({ eventId, refreshKey }) {
  const [report, setReport] = useState(null);
  const [loading, setLoading] = useState(true);
  const [busyId, setBusyId] = useState(null);
  const [error, setError] = useState('');

  const load = useCallback(async () => {
    setLoading(true);
    setError('');
    try {
      setReport(await attendanceService.getAttendanceReport(eventId));
    } catch (requestError) {
      setError(getApiErrorMessage(requestError, 'Could not load this attendance report.'));
    } finally {
      setLoading(false);
    }
  }, [eventId, refreshKey]);

  useEffect(() => { load(); }, [load]);

  const updateAttendance = async (bookingId, isPresent) => {
    setBusyId(bookingId);
    setError('');
    try {
      await attendanceService.markAttendance(eventId, bookingId, isPresent);
      await load();
    } catch (requestError) {
      setError(getApiErrorMessage(requestError, 'Could not update attendance.'));
    } finally {
      setBusyId(null);
    }
  };

  return (
    <section>
      <PageHeading
        title={report?.eventTitle || 'Attendance report'}
        description={report?.isEventCancelled
          ? 'This event was cancelled; attendance changes are disabled.'
          : 'Confirmed participants and their attendance status.'}
      />
      <InlineError>{error}</InlineError>
      {loading ? <LoadingState label="Loading attendance report…" /> : report && (
        <>
          <div className="mb-5 grid gap-3 sm:grid-cols-4">
            {[
              ['Participants', report.totalParticipants],
              ['Present', report.presentCount],
              ['Absent', report.absentCount],
              ['Not Marked', report.unmarkedCount],
            ].map(([label, count]) => <article key={label} className="rounded-xl border border-slate-200 bg-white p-4"><p className="text-sm text-slate-500">{label}</p><p className="mt-1 text-2xl font-bold">{count}</p></article>)}
          </div>
          {report.participants.length ? (
            <div className="overflow-x-auto rounded-xl border border-slate-200 bg-white">
              <table className="w-full min-w-[720px] text-left text-sm">
                <thead className="bg-slate-50 text-xs uppercase text-slate-500"><tr><th className="px-4 py-3">Participant</th><th className="px-4 py-3">Email</th><th className="px-4 py-3">Status</th><th className="px-4 py-3">Actions</th></tr></thead>
                <tbody className="divide-y divide-slate-100">
                  {report.participants.map((participant) => (
                    <tr key={participant.bookingId}>
                      <td className="px-4 py-3 font-medium">{participant.participantName}</td>
                      <td className="px-4 py-3 text-slate-600">{participant.participantEmail}</td>
                      <td className="px-4 py-3"><StatusBadge>{participant.isEventCancelled ? 'Event Cancelled' : participant.markedAt ? (participant.isPresent ? 'Present' : 'Absent') : 'Not Marked'}</StatusBadge></td>
                      <td className="px-4 py-3">
                        <div className="flex gap-2">
                          <button disabled={report.isEventCancelled || busyId === participant.bookingId || (participant.isPresent && participant.markedAt)} onClick={() => updateAttendance(participant.bookingId, true)} className="rounded-md border border-emerald-300 px-2.5 py-1.5 text-xs font-semibold text-emerald-800 disabled:opacity-40">Present</button>
                          <button disabled={report.isEventCancelled || busyId === participant.bookingId || (participant.isPresent === false && participant.markedAt)} onClick={() => updateAttendance(participant.bookingId, false)} className="rounded-md border border-rose-300 px-2.5 py-1.5 text-xs font-semibold text-rose-800 disabled:opacity-40">Absent</button>
                          <button disabled={report.isEventCancelled || busyId === participant.bookingId || !participant.markedAt} onClick={() => updateAttendance(participant.bookingId, null)} className="rounded-md border border-slate-300 px-2.5 py-1.5 text-xs font-semibold text-slate-700 disabled:opacity-40">Reset</button>
                        </div>
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          ) : <EmptyState>No confirmed participants are available for this event.</EmptyState>}
        </>
      )}
    </section>
  );
}

export function EventAttendancePage() {
  const { eventId } = useParams();
  const [refreshKey, setRefreshKey] = useState(0);
  return (
    <>
      <Link to="/organiser/events" className="mb-5 inline-block text-sm font-semibold text-indigo-700 hover:underline">← Manage events</Link>
      <BookingRosterContent eventId={eventId} onBookingsChanged={() => setRefreshKey((key) => key + 1)} />
      <AttendanceReportContent eventId={eventId} refreshKey={refreshKey} />
    </>
  );
}

export function AdminDashboardPage() {
  return (
    <section>
      <PageHeading title="Super Admin" description="Manage user access and review system-wide event and attendance reports." />
      <div className="grid gap-4 md:grid-cols-3">
        <article className="rounded-xl border border-slate-200 bg-white p-5">
          <h2 className="font-semibold">User management</h2>
          <p className="mt-2 text-sm text-slate-600">Search accounts, review assigned roles, and activate or deactivate users.</p>
          <Link to="/admin/users" className="mt-4 inline-block font-semibold text-indigo-700 hover:underline">Manage users</Link>
        </article>
        <article className="rounded-xl border border-slate-200 bg-white p-5">
          <h2 className="font-semibold">Role management</h2>
          <p className="mt-2 text-sm text-slate-600">Assign supported roles to user accounts.</p>
          <Link to="/admin/roles" className="mt-4 inline-block font-semibold text-indigo-700 hover:underline">Manage roles</Link>
        </article>
        <article className="rounded-xl border border-slate-200 bg-white p-5">
          <h2 className="font-semibold">Reports</h2>
          <p className="mt-2 text-sm text-slate-600">Review aggregate event and attendance totals, with optional date filters.</p>
          <Link to="/admin/reports" className="mt-4 inline-block font-semibold text-indigo-700 hover:underline">Open reports</Link>
        </article>
      </div>
    </section>
  );
}

export function AdminUsersPage() {
  const { user } = useAuth();
  const [search, setSearch] = useState('');
  const [activity, setActivity] = useState('');
  const [appliedSearch, setAppliedSearch] = useState('');
  const [appliedActivity, setAppliedActivity] = useState('');
  const [pageNumber, setPageNumber] = useState(1);
  const [result, setResult] = useState(null);
  const [loading, setLoading] = useState(true);
  const [busyId, setBusyId] = useState(null);
  const [error, setError] = useState('');
  const [message, setMessage] = useState('');

  const load = useCallback(async () => {
    setLoading(true);
    setError('');
    try {
      const params = { pageNumber, pageSize: 20 };
      if (appliedSearch) params.search = appliedSearch;
      if (appliedActivity) params.isActive = appliedActivity === 'active';
      setResult(await adminService.getUsers(params));
    } catch (requestError) {
      setError(getApiErrorMessage(requestError, 'Could not load user accounts.'));
    } finally {
      setLoading(false);
    }
  }, [appliedActivity, appliedSearch, pageNumber]);

  useEffect(() => { load(); }, [load]);

  const applyFilters = (event) => {
    event.preventDefault();
    setPageNumber(1);
    setAppliedSearch(search.trim());
    setAppliedActivity(activity);
  };

  const toggleStatus = async (account) => {
    setBusyId(account.id);
    setError('');
    setMessage('');
    try {
      const updated = await adminService.updateUserStatus(account.id, !account.isActive);
      if (appliedActivity && (appliedActivity === 'active') !== updated.isActive) {
        await load();
      } else {
        setResult((current) => ({
          ...current,
          items: current.items.map((item) => (item.id === updated.id ? updated : item))
        }));
      }
      setMessage(`${updated.fullName}'s account is now ${updated.isActive ? 'active' : 'inactive'}.`);
    } catch (requestError) {
      setError(getApiErrorMessage(requestError, 'Could not update this account.'));
    } finally {
      setBusyId(null);
    }
  };

  return (
    <section>
      <PageHeading title="User management" description="Search user accounts and update their active status." />
      <InlineError>{error}</InlineError>
      {message && <p role="status" className="mb-4 rounded-lg bg-emerald-50 px-4 py-3 text-sm text-emerald-800">{message}</p>}
      <form onSubmit={applyFilters} className="mb-5 flex flex-wrap items-end gap-3 rounded-xl border border-slate-200 bg-white p-4">
        <label className="min-w-56 flex-1 text-sm font-medium">
          Search name or email
          <input value={search} onChange={(event) => setSearch(event.target.value)} className="mt-1 w-full rounded-lg border border-slate-300 px-3 py-2" />
        </label>
        <label className="text-sm font-medium">
          Account status
          <select value={activity} onChange={(event) => setActivity(event.target.value)} className="mt-1 block rounded-lg border border-slate-300 bg-white px-3 py-2">
            <option value="">All accounts</option>
            <option value="active">Active</option>
            <option value="inactive">Inactive</option>
          </select>
        </label>
        <button type="submit" className="rounded-lg bg-indigo-600 px-4 py-2 text-sm font-semibold text-white hover:bg-indigo-700">Search</button>
      </form>
      {loading ? <LoadingState label="Loading user accounts…" /> : result?.items.length ? (
        <>
          <div className="overflow-x-auto rounded-xl border border-slate-200 bg-white">
            <table className="w-full min-w-[760px] text-left text-sm">
              <thead className="bg-slate-50 text-xs uppercase text-slate-500"><tr><th className="px-4 py-3">User</th><th className="px-4 py-3">Roles</th><th className="px-4 py-3">Status</th><th className="px-4 py-3">Created</th><th className="px-4 py-3">Action</th></tr></thead>
              <tbody className="divide-y divide-slate-100">
                {result.items.map((account) => (
                  <tr key={account.id}>
                    <td className="px-4 py-3"><p className="font-medium">{account.fullName}</p><p className="text-slate-500">{account.email}</p></td>
                    <td className="px-4 py-3 text-slate-600">{account.roles.join(', ') || 'No roles'}</td>
                    <td className="px-4 py-3"><StatusBadge>{account.isActive ? 'Active' : 'Inactive'}</StatusBadge></td>
                    <td className="px-4 py-3 text-slate-600">{formatDateTime(account.createdAt)}</td>
                    <td className="px-4 py-3">
                      <button
                        type="button"
                        disabled={busyId === account.id || account.id === user.id}
                        onClick={() => toggleStatus(account)}
                        className="rounded-md border border-slate-300 px-2.5 py-1.5 text-xs font-semibold disabled:opacity-40"
                        title={account.id === user.id ? 'You cannot change your own account status.' : undefined}
                      >
                        {busyId === account.id ? 'Saving…' : account.isActive ? 'Deactivate' : 'Activate'}
                      </button>
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
          <div className="mt-4 flex items-center justify-between text-sm text-slate-600">
            <span>{result.totalCount} users · page {result.pageNumber} of {result.totalPages}</span>
            <div className="flex gap-2">
              <button type="button" disabled={!result.hasPreviousPage} onClick={() => setPageNumber((page) => page - 1)} className="rounded-md border border-slate-300 px-3 py-1.5 disabled:opacity-40">Previous</button>
              <button type="button" disabled={!result.hasNextPage} onClick={() => setPageNumber((page) => page + 1)} className="rounded-md border border-slate-300 px-3 py-1.5 disabled:opacity-40">Next</button>
            </div>
          </div>
        </>
      ) : !error ? <EmptyState>No user accounts match these filters.</EmptyState> : null}
      {!loading && error && <button type="button" onClick={load} className="mt-3 text-sm font-semibold text-indigo-700 hover:underline">Retry</button>}
    </section>
  );
}

export function AdminRolesPage() {
  const { user } = useAuth();
  const [search, setSearch] = useState('');
  const [appliedSearch, setAppliedSearch] = useState('');
  const [pageNumber, setPageNumber] = useState(1);
  const [users, setUsers] = useState(null);
  const [roles, setRoles] = useState([]);
  const [selectedUser, setSelectedUser] = useState(null);
  const [selectedRoles, setSelectedRoles] = useState([]);
  const [usersLoading, setUsersLoading] = useState(true);
  const [rolesLoading, setRolesLoading] = useState(true);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState('');
  const [rolesLoadError, setRolesLoadError] = useState('');
  const [rolesError, setRolesError] = useState('');
  const [message, setMessage] = useState('');

  const loadUsers = useCallback(async () => {
    setUsersLoading(true);
    setError('');
    try {
      setUsers(await adminService.getUsers({
        search: appliedSearch || undefined,
        pageNumber,
        pageSize: 20
      }));
    } catch (requestError) {
      setError(getApiErrorMessage(requestError, 'Could not load users.'));
    } finally {
      setUsersLoading(false);
    }
  }, [appliedSearch, pageNumber]);

  useEffect(() => { loadUsers(); }, [loadUsers]);

  useEffect(() => {
    adminService.getRoles()
      .then(setRoles)
      .catch((requestError) => setRolesLoadError(getApiErrorMessage(requestError, 'Could not load available roles.')))
      .finally(() => setRolesLoading(false));
  }, []);

  const searchUsers = (event) => {
    event.preventDefault();
    setPageNumber(1);
    setAppliedSearch(search.trim());
    setSelectedUser(null);
    setMessage('');
  };

  const selectUser = (account) => {
    setSelectedUser(account);
    setSelectedRoles([...account.roles]);
    setMessage('');
    setRolesError('');
  };

  const saveRoles = async () => {
    if (!selectedUser || selectedRoles.length === 0) return;
    setBusy(true);
    setRolesError('');
    setMessage('');
    try {
      const updated = await adminService.updateUserRoles(selectedUser.id, selectedRoles);
      setRoles((current) => current.map((role) => {
        const wasAssigned = selectedUser.roles.includes(role.name);
        const isAssigned = updated.roles.includes(role.name);
        return { ...role, userCount: role.userCount + Number(isAssigned) - Number(wasAssigned) };
      }));
      setSelectedUser(updated);
      setSelectedRoles([...updated.roles]);
      setUsers((current) => ({
        ...current,
        items: current.items.map((account) => (account.id === updated.id ? updated : account))
      }));
      setMessage(`Roles updated for ${updated.fullName}.`);
    } catch (requestError) {
      setRolesError(getApiErrorMessage(requestError, 'Could not update this user’s roles.'));
    } finally {
      setBusy(false);
    }
  };

  const selectableRoles = roles.filter((role) =>
    role.name !== 'SuperAdmin' || selectedUser?.roles.includes(role.name));

  return (
    <section>
      <PageHeading title="Role management" description="Assign Participant and Event Organiser roles. Super Admin access is provisioned only through bootstrap configuration." />
      <InlineError>{error}</InlineError>
      {message && <p role="status" className="mb-4 rounded-lg bg-emerald-50 px-4 py-3 text-sm text-emerald-800">{message}</p>}
      <div className="mb-5 grid gap-3 sm:grid-cols-3">
        {rolesLoading ? <LoadingState label="Loading roles…" /> : roles.map((role) => (
          <article key={role.name} className="rounded-xl border border-slate-200 bg-white p-4">
            <p className="font-semibold">{role.name}</p>
            <p className="mt-1 text-sm text-slate-500">{role.userCount} assigned</p>
          </article>
        ))}
      </div>
      <InlineError>{rolesLoadError || rolesError}</InlineError>
      <form onSubmit={searchUsers} className="mb-5 flex flex-wrap items-end gap-3 rounded-xl border border-slate-200 bg-white p-4">
        <label className="min-w-56 flex-1 text-sm font-medium">
          Find a user by name or email
          <input value={search} onChange={(event) => setSearch(event.target.value)} className="mt-1 w-full rounded-lg border border-slate-300 px-3 py-2" />
        </label>
        <button type="submit" className="rounded-lg bg-indigo-600 px-4 py-2 text-sm font-semibold text-white hover:bg-indigo-700">Search</button>
      </form>
      {usersLoading ? <LoadingState label="Loading users…" /> : users?.items.length ? (
        <>
          <div className="overflow-x-auto rounded-xl border border-slate-200 bg-white">
            <table className="w-full min-w-[600px] text-left text-sm">
              <thead className="bg-slate-50 text-xs uppercase text-slate-500"><tr><th className="px-4 py-3">User</th><th className="px-4 py-3">Current roles</th><th className="px-4 py-3">Action</th></tr></thead>
              <tbody className="divide-y divide-slate-100">
                {users.items.map((account) => (
                  <tr key={account.id} className={selectedUser?.id === account.id ? 'bg-indigo-50/50' : ''}>
                    <td className="px-4 py-3"><p className="font-medium">{account.fullName}</p><p className="text-slate-500">{account.email}</p></td>
                    <td className="px-4 py-3 text-slate-600">{account.roles.join(', ') || 'No roles'}</td>
                    <td className="px-4 py-3">
                      <button type="button" disabled={account.id === user.id} onClick={() => selectUser(account)} className="rounded-md border border-slate-300 px-2.5 py-1.5 text-xs font-semibold disabled:opacity-40" title={account.id === user.id ? 'You cannot change your own roles.' : undefined}>
                        Edit roles
                      </button>
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
          <div className="mt-4 flex items-center justify-between text-sm text-slate-600">
            <span>{users.totalCount} users · page {users.pageNumber} of {users.totalPages}</span>
            <div className="flex gap-2">
              <button type="button" disabled={!users.hasPreviousPage} onClick={() => setPageNumber((page) => page - 1)} className="rounded-md border border-slate-300 px-3 py-1.5 disabled:opacity-40">Previous</button>
              <button type="button" disabled={!users.hasNextPage} onClick={() => setPageNumber((page) => page + 1)} className="rounded-md border border-slate-300 px-3 py-1.5 disabled:opacity-40">Next</button>
            </div>
          </div>
        </>
      ) : !error ? <EmptyState>No users match this search.</EmptyState> : null}
      {selectedUser && (
        <article className="mt-6 rounded-xl border border-slate-200 bg-white p-5">
          <h2 className="font-semibold">Roles for {selectedUser.fullName}</h2>
          {roles.length ? (
            <fieldset className="mt-4 flex flex-wrap gap-4" disabled={selectedUser.id === user.id || rolesLoading}>
              <legend className="sr-only">Select roles for this user</legend>
              {selectableRoles.map((role) => (
                <label key={role.name} className="flex items-center gap-2 text-sm">
                  <input
                    type="checkbox"
                    checked={selectedRoles.includes(role.name)}
                    onChange={(event) => setSelectedRoles((current) => (
                      event.target.checked
                        ? [...current, role.name]
                        : current.filter((name) => name !== role.name)
                    ))}
                  />
                  {role.name}
                </label>
              ))}
            </fieldset>
          ) : !rolesLoading && !rolesLoadError && !rolesError ? <EmptyState>No supported roles are configured.</EmptyState> : null}
          <p className="mt-3 text-xs text-slate-500">At least one role must remain assigned. Role changes invalidate existing sessions; the user must sign in again to receive updated access.</p>
          <button type="button" disabled={busy || selectedRoles.length === 0 || selectedUser.id === user.id} onClick={saveRoles} className="mt-4 rounded-lg bg-indigo-600 px-4 py-2 text-sm font-semibold text-white disabled:opacity-50">
            {busy ? 'Saving…' : 'Save roles'}
          </button>
        </article>
      )}
      {!usersLoading && error && <button type="button" onClick={loadUsers} className="mt-3 text-sm font-semibold text-indigo-700 hover:underline">Retry</button>}
    </section>
  );
}

export function AdminReportsPage() {
  const [events, setEvents] = useState([]);
  const [eventId, setEventId] = useState('');
  const [eventsLoading, setEventsLoading] = useState(true);
  const [eventsError, setEventsError] = useState('');
  const [fromDate, setFromDate] = useState('');
  const [toDate, setToDate] = useState('');
  const [reports, setReports] = useState(null);
  const [reportsLoading, setReportsLoading] = useState(true);
  const [reportsError, setReportsError] = useState('');

  const loadAggregates = async (params = {}) => {
    setReportsLoading(true);
    setReportsError('');
    try {
      const [eventAggregate, attendanceAggregate] = await Promise.all([
        reportsService.getEventAggregate(params),
        reportsService.getAttendanceAggregate(params)
      ]);
      setReports({ events: eventAggregate, attendance: attendanceAggregate });
    } catch (requestError) {
      setReportsError(getApiErrorMessage(requestError, 'Could not load aggregate reports.'));
    } finally {
      setReportsLoading(false);
    }
  };

  useEffect(() => {
    getAllEventsForAdmin()
      .then((items) => {
        setEvents(items);
        if (items.length) setEventId(String(items[0].id));
      })
      .catch((requestError) => setEventsError(getApiErrorMessage(requestError, 'Could not load events for attendance reports.')))
      .finally(() => setEventsLoading(false));
    loadAggregates();
  }, []);

  const getDateRangeParams = () => {
    const params = {};
    if (fromDate) params.fromDate = `${fromDate}T00:00:00`;
    if (toDate) params.toDate = `${toDate}T23:59:59.999`;
    return params;
  };

  const applyDateRange = (event) => {
    event.preventDefault();
    loadAggregates(getDateRangeParams());
  };

  return (
    <section>
      <PageHeading title="System reports" description="Aggregate event and attendance summaries, with optional event start-date filters." />
      <form onSubmit={applyDateRange} className="mb-5 flex flex-wrap items-end gap-3 rounded-xl border border-slate-200 bg-white p-4">
        <label className="text-sm font-medium">
          From date
          <input type="date" value={fromDate} onChange={(event) => setFromDate(event.target.value)} className="mt-1 block rounded-lg border border-slate-300 px-3 py-2" />
        </label>
        <label className="text-sm font-medium">
          To date
          <input type="date" value={toDate} onChange={(event) => setToDate(event.target.value)} className="mt-1 block rounded-lg border border-slate-300 px-3 py-2" />
        </label>
        <button type="submit" className="rounded-lg bg-indigo-600 px-4 py-2 text-sm font-semibold text-white hover:bg-indigo-700">Apply dates</button>
        <button type="button" onClick={() => { setFromDate(''); setToDate(''); loadAggregates(); }} className="rounded-lg border border-slate-300 px-4 py-2 text-sm font-semibold hover:bg-slate-50">Clear</button>
      </form>
      <InlineError>{reportsError}</InlineError>
      {reportsLoading ? <LoadingState label="Loading aggregate reports…" /> : reports && (
        <div className="space-y-8">
          <section>
            <PageHeading title="Event summary" />
            <div className="grid gap-3 sm:grid-cols-2 lg:grid-cols-4">
              {[
                ['Total events', reports.events.totalEvents],
                ['Draft', reports.events.draftEvents],
                ['Published', reports.events.publishedEvents],
                ['Cancelled', reports.events.cancelledEvents],
                ['Completed', reports.events.completedEvents],
                ['Confirmed bookings', reports.events.confirmedBookings],
                ['Waitlisted bookings', reports.events.waitlistedBookings],
                ['Cancelled bookings', reports.events.cancelledBookings],
              ].map(([label, value]) => <article key={label} className="rounded-xl border border-slate-200 bg-white p-4"><p className="text-sm text-slate-500">{label}</p><p className="mt-1 text-2xl font-bold">{value}</p></article>)}
            </div>
            <h3 className="mb-3 mt-5 font-semibold">Events by category</h3>
            {reports.events.eventsByCategory.length ? (
              <div className="overflow-x-auto rounded-xl border border-slate-200 bg-white">
                <table className="w-full text-left text-sm">
                  <thead className="bg-slate-50 text-xs uppercase text-slate-500"><tr><th className="px-4 py-3">Category</th><th className="px-4 py-3">Events</th></tr></thead>
                  <tbody className="divide-y divide-slate-100">
                    {reports.events.eventsByCategory.map((category) => <tr key={category.categoryId}><td className="px-4 py-3">{category.categoryName}</td><td className="px-4 py-3">{category.eventCount}</td></tr>)}
                  </tbody>
                </table>
              </div>
            ) : <EmptyState>No event categories are included in this date range.</EmptyState>}
          </section>
          <section>
            <PageHeading title="Attendance summary" />
            <div className="mb-5 grid gap-3 sm:grid-cols-2 lg:grid-cols-5">
              {[
                ['Events', reports.attendance.totalEvents],
                ['Participants', reports.attendance.totalParticipants],
                ['Present', reports.attendance.presentCount],
                ['Absent', reports.attendance.absentCount],
                ['Unmarked', reports.attendance.unmarkedCount],
              ].map(([label, value]) => <article key={label} className="rounded-xl border border-slate-200 bg-white p-4"><p className="text-sm text-slate-500">{label}</p><p className="mt-1 text-2xl font-bold">{value}</p></article>)}
            </div>
            {reports.attendance.events.length ? (
              <div className="overflow-x-auto rounded-xl border border-slate-200 bg-white">
                <table className="w-full min-w-[700px] text-left text-sm">
                  <thead className="bg-slate-50 text-xs uppercase text-slate-500"><tr><th className="px-4 py-3">Event</th><th className="px-4 py-3">Date</th><th className="px-4 py-3">Participants</th><th className="px-4 py-3">Present</th><th className="px-4 py-3">Absent</th><th className="px-4 py-3">Unmarked</th></tr></thead>
                  <tbody className="divide-y divide-slate-100">
                    {reports.attendance.events.map((summary) => (
                      <tr key={summary.eventId}>
                        <td className="px-4 py-3 font-medium">{summary.eventTitle}</td>
                        <td className="px-4 py-3 text-slate-600">{formatDateTime(summary.startDate)}</td>
                        <td className="px-4 py-3">{summary.totalParticipants}</td>
                        <td className="px-4 py-3">{summary.presentCount}</td>
                        <td className="px-4 py-3">{summary.absentCount}</td>
                        <td className="px-4 py-3">{summary.unmarkedCount}</td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            ) : <EmptyState>No events are included in this date range.</EmptyState>}
          </section>
        </div>
      )}
      {!reportsLoading && reportsError && <button type="button" onClick={() => loadAggregates(getDateRangeParams())} className="mt-3 text-sm font-semibold text-indigo-700 hover:underline">Retry</button>}

      <section className="mt-10 border-t border-slate-200 pt-8">
        <PageHeading title="Per-event attendance" description="Select an event to view and update its confirmed-participant attendance." />
        <InlineError>{eventsError}</InlineError>
        {eventsLoading ? <LoadingState label="Loading report events…" /> : events.length ? (
          <>
            <label className="mb-6 block max-w-xl text-sm font-medium">
              Event
              <select value={eventId} onChange={(event) => setEventId(event.target.value)} className="mt-1 w-full rounded-lg border border-slate-300 bg-white px-3 py-2">
                {events.map((event) => <option key={event.id} value={event.id}>{event.title} · {event.statusName}</option>)}
              </select>
            </label>
            {eventId && <AttendanceReportContent key={eventId} eventId={eventId} refreshKey={0} />}
          </>
        ) : !eventsError ? <EmptyState>No events are available for reporting.</EmptyState> : null}
      </section>
    </section>
  );
}
