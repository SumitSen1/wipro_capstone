import { CalendarDays, LogOut } from 'lucide-react';
import { Link, NavLink, Outlet, useNavigate } from 'react-router-dom';
import { useAuth } from '../auth/AuthContext';

const roleTitles = {
  SuperAdmin: 'Super Admin',
  EventOrganiser: 'Event Organiser',
  Participant: 'Participant',
};

export default function AppShell() {
  const { user, signOut } = useAuth();
  const navigate = useNavigate();
  const isParticipant = user.roles.includes('Participant');
  const isOrganiser = user.roles.includes('EventOrganiser');
  const isAdmin = user.roles.includes('SuperAdmin');
  const navItems = [
    ...(isParticipant ? [
      { to: '/', label: 'Browse events' },
      { to: '/bookings', label: 'My bookings' },
      { to: '/attendance/mine', label: 'Attendance' },
    ] : []),
    ...(isOrganiser ? [
      { to: '/organiser', label: 'Dashboard' },
      { to: '/organiser/events', label: 'Manage events' },
    ] : []),
    ...(isAdmin ? [
      { to: '/admin', label: 'Dashboard' },
      { to: '/organiser/events', label: 'Manage events' },
      { to: '/admin/reports', label: 'Reports' },
      { to: '/admin/users', label: 'Users' },
      { to: '/admin/roles', label: 'Roles' },
    ] : []),
    { to: '/profile', label: 'My profile' },
    { to: '/notifications', label: 'Notifications' },
  ];

  const logout = () => {
    signOut();
    navigate('/login', { replace: true });
  };

  return (
    <div className="min-h-screen bg-slate-50 text-slate-900">
      <header className="border-b border-slate-200 bg-white">
        <div className="mx-auto flex min-h-16 max-w-7xl flex-wrap items-center justify-between gap-3 px-4 py-3 sm:px-6">
          <Link to="/dashboard" className="flex items-center gap-2 font-bold text-indigo-700">
            <CalendarDays aria-hidden="true" />
            <span>Event Management</span>
          </Link>
          <div className="flex items-center gap-4">
            <div className="text-right">
              <p className="text-sm font-semibold">{user.fullName}</p>
              <p className="text-xs text-slate-500">
                {user.roles.map((role) => roleTitles[role] || role).join(', ')}
              </p>
            </div>
            <button
              type="button"
              onClick={logout}
              className="inline-flex items-center gap-2 rounded-lg border border-slate-300 px-3 py-2 text-sm hover:bg-slate-100"
            >
              <LogOut size={16} aria-hidden="true" />
              Sign out
            </button>
          </div>
        </div>
        <nav aria-label="Main navigation" className="mx-auto flex max-w-7xl gap-2 overflow-x-auto px-4 pb-3 sm:px-6">
          {navItems.map((item) => (
            <NavLink
              key={item.to}
              to={item.to}
              end={item.to === '/'}
              className={({ isActive }) => `whitespace-nowrap rounded-lg px-3 py-2 text-sm font-medium ${isActive ? 'bg-indigo-50 text-indigo-700' : 'text-slate-600 hover:bg-slate-100'}`}
            >
              {item.label}
            </NavLink>
          ))}
        </nav>
      </header>
      <main className="mx-auto max-w-7xl px-4 py-8 sm:px-6">
        <Outlet />
      </main>
    </div>
  );
}
