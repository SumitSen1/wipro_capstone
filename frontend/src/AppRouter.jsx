import { BrowserRouter, Link, Navigate, Outlet, Route, Routes, useNavigate } from 'react-router-dom';
import App from './App.jsx';
import { AuthProvider, useAuth } from './auth/AuthContext';
import ProtectedRoute from './auth/ProtectedRoute';
import { getDashboardPath, roleGroups } from './auth/routeAccess';
import AppShell from './components/AppShell';
import {
  ForgotPasswordPage,
  LoginPage,
  RegisterPage,
  ResetPasswordPage,
} from './pages/AuthPages';
import {
  AttendanceHistoryPage,
  BookingHistoryPage,
  EventDetailPage,
  EventListPage,
  NotificationsPage,
} from './pages/ParticipantPages';
import {
  AdminDashboardPage,
  AdminReportsPage,
  AdminRolesPage,
  AdminUsersPage,
  EventAttendancePage,
  EventFormPage,
  ManageEventsPage,
  OrganiserDashboardPage,
} from './pages/OrganiserPages';
import ProfilePage from './pages/ProfilePage';

function SessionLoading() {
  return (
    <main className="grid min-h-screen place-items-center bg-slate-50 text-slate-600">
      <p role="status">Restoring your session…</p>
    </main>
  );
}

function PublicOnly() {
  const { user, loading } = useAuth();
  if (loading) return <SessionLoading />;
  return user ? <Navigate to="/dashboard" replace /> : <Outlet />;
}

function DashboardRedirect() {
  const { user } = useAuth();
  const destination = getDashboardPath(user.roles);
  return destination
    ? <Navigate to={destination} replace />
    : <Navigate to="/forbidden" replace />;
}

function RoleDashboard({ title, summary }) {
  const navigate = useNavigate();
  return (
    <section className="rounded-2xl border border-slate-200 bg-white p-7 shadow-sm">
      <p className="text-sm font-semibold uppercase tracking-wide text-indigo-600">Workspace</p>
      <h1 className="mt-2 text-2xl font-bold">{title}</h1>
      <p className="mt-2 text-slate-600">{summary}</p>
      <button
        type="button"
        onClick={() => navigate('/health')}
        className="mt-5 rounded-lg border border-slate-300 px-4 py-2 text-sm font-semibold hover:bg-slate-50"
      >
        Check API health
      </button>
    </section>
  );
}

function ForbiddenPage() {
  return (
    <main className="grid min-h-screen place-items-center bg-slate-50 px-4">
      <section className="rounded-xl border border-slate-200 bg-white p-8 text-center">
        <h1 className="text-2xl font-bold">Access denied</h1>
        <p className="mt-2 text-slate-600">Your account does not have a role permitted to open this page.</p>
        <Link className="mt-5 inline-block font-semibold text-indigo-700 hover:underline" to="/dashboard">Return to your workspace</Link>
      </section>
    </main>
  );
}

function NotFoundPage() {
  return (
    <main className="grid min-h-screen place-items-center bg-slate-50 px-4">
      <section className="text-center">
        <h1 className="text-2xl font-bold">Page not found</h1>
        <Link className="mt-3 inline-block font-semibold text-indigo-700 hover:underline" to="/">Return home</Link>
      </section>
    </main>
  );
}

export default function AppRouter() {
  return (
    <BrowserRouter>
      <AuthProvider>
        <Routes>
          <Route path="/" element={<EventListPage />} />
          <Route path="/events/:eventId" element={<EventDetailPage />} />
          <Route path="/health" element={<App />} />
          <Route element={<PublicOnly />}>
            <Route path="/login" element={<LoginPage />} />
            <Route path="/register" element={<RegisterPage />} />
            <Route path="/forgot-password" element={<ForgotPasswordPage />} />
            <Route path="/reset-password" element={<ResetPasswordPage />} />
          </Route>
          <Route path="/forbidden" element={<ForbiddenPage />} />
          <Route element={<ProtectedRoute />}>
            <Route element={<AppShell />}>
              <Route path="/dashboard" element={<DashboardRedirect />} />
              <Route path="/profile" element={<ProfilePage />} />
              <Route element={<ProtectedRoute allowedRoles={roleGroups.participant} />}>
                <Route path="/participant" element={<RoleDashboard title="Participant workspace" summary="Browse published events, review bookings and waitlist status, and keep up with notifications." />} />
                <Route path="/bookings" element={<BookingHistoryPage />} />
                <Route path="/attendance/mine" element={<AttendanceHistoryPage />} />
              </Route>
              <Route path="/notifications" element={<NotificationsPage />} />
              <Route element={<ProtectedRoute allowedRoles={roleGroups.organiser} />}>
                <Route path="/organiser" element={<OrganiserDashboardPage />} />
              </Route>
              <Route element={<ProtectedRoute allowedRoles={roleGroups.eventManagement} />}>
                <Route path="/organiser/events" element={<ManageEventsPage />} />
                <Route path="/organiser/events/new" element={<EventFormPage />} />
                <Route path="/organiser/events/:eventId/edit" element={<EventFormPage />} />
                <Route path="/organiser/events/:eventId/attendance" element={<EventAttendancePage />} />
              </Route>
              <Route element={<ProtectedRoute allowedRoles={roleGroups.admin} />}>
                <Route path="/admin" element={<AdminDashboardPage />} />
                <Route path="/admin/reports" element={<AdminReportsPage />} />
                <Route path="/admin/users" element={<AdminUsersPage />} />
                <Route path="/admin/roles" element={<AdminRolesPage />} />
              </Route>
            </Route>
          </Route>
          <Route path="*" element={<NotFoundPage />} />
        </Routes>
      </AuthProvider>
    </BrowserRouter>
  );
}
