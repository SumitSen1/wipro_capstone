import { Navigate, Outlet, useLocation } from 'react-router-dom';
import { useAuth } from './AuthContext';
import { hasAllowedRole } from './routeAccess';

function LoadingSession() {
  return (
    <main className="grid min-h-screen place-items-center bg-slate-50 text-slate-600">
      <p role="status">Restoring your session…</p>
    </main>
  );
}

export default function ProtectedRoute({ allowedRoles }) {
  const { user, loading } = useAuth();
  const location = useLocation();

  if (loading) return <LoadingSession />;
  if (!user) {
    return <Navigate to="/login" state={{ from: location }} replace />;
  }
  if (!hasAllowedRole(user.roles, allowedRoles)) {
    return <Navigate to="/forbidden" replace />;
  }

  return <Outlet />;
}
