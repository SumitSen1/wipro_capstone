import { useEffect, useState } from 'react';
import { Link, Navigate, useLocation, useNavigate } from 'react-router-dom';
import { getApiErrorMessage } from '../services/api';
import { requestPasswordReset, resetPassword } from '../services/authService';
import { useAuth } from '../auth/AuthContext';
import { parsePasswordResetFragment } from '../auth/passwordResetLink';
import { getSafeReturnPath } from '../auth/safeReturnPath';

function AuthFrame({ title, description, children, footer }) {
  return (
    <main className="grid min-h-screen place-items-center bg-slate-50 px-4 py-10">
      <section className="w-full max-w-md rounded-2xl border border-slate-200 bg-white p-7 shadow-sm">
        <Link to="/" className="text-sm font-semibold text-indigo-700">Event Management</Link>
        <h1 className="mt-5 text-2xl font-bold">{title}</h1>
        <p className="mt-1 text-sm text-slate-600">{description}</p>
        <div className="mt-6">{children}</div>
        <p className="mt-6 border-t border-slate-100 pt-4 text-sm text-slate-600">{footer}</p>
      </section>
    </main>
  );
}

function Field({
  label,
  type = 'text',
  value,
  onChange,
  required = true,
  autoComplete,
  minLength,
  maxLength,
}) {
  return (
    <label className="block text-sm font-medium text-slate-700">
      {label}
      <input
        className="mt-1 w-full rounded-lg border border-slate-300 px-3 py-2 text-slate-900 outline-none focus:border-indigo-500 focus:ring-2 focus:ring-indigo-100"
        type={type}
        value={value}
        onChange={onChange}
        required={required}
        autoComplete={autoComplete}
        minLength={minLength}
        maxLength={maxLength}
      />
    </label>
  );
}

function FormError({ children }) {
  return children ? (
    <p className="rounded-lg border border-rose-200 bg-rose-50 px-3 py-2 text-sm text-rose-800" role="alert">
      {children}
    </p>
  ) : null;
}

export function LoginPage() {
  const { user, sessionError, signIn } = useAuth();
  const navigate = useNavigate();
  const location = useLocation();
  const [email, setEmail] = useState('');
  const [password, setPassword] = useState('');
  const [error, setError] = useState('');
  const [submitting, setSubmitting] = useState(false);

  if (user) return <Navigate to="/dashboard" replace />;

  const submit = async (event) => {
    event.preventDefault();
    setError('');
    setSubmitting(true);
    try {
      await signIn({ email, password });
      navigate(getSafeReturnPath(location.state?.from?.pathname), { replace: true });
    } catch (requestError) {
      setError(getApiErrorMessage(requestError, 'Sign in failed. Check your email and password.'));
    } finally {
      setSubmitting(false);
    }
  };

  return (
    <AuthFrame
      title="Sign in"
      description="Sign in to continue to your event workspace."
      footer={<>New to the platform? <Link className="font-semibold text-indigo-700 hover:underline" to="/register">Create an account</Link><br /><Link className="mt-2 inline-block font-semibold text-indigo-700 hover:underline" to="/forgot-password">Forgot your password?</Link></>}
    >
      <form className="space-y-4" onSubmit={submit}>
        <FormError>{error || sessionError}</FormError>
        <Field label="Email" type="email" value={email} onChange={(event) => setEmail(event.target.value)} autoComplete="email" />
        <Field label="Password" type="password" value={password} onChange={(event) => setPassword(event.target.value)} autoComplete="current-password" />
        <button
          type="submit"
          disabled={submitting}
          className="w-full rounded-lg bg-indigo-600 px-4 py-2.5 font-semibold text-white hover:bg-indigo-700 disabled:cursor-not-allowed disabled:opacity-60"
        >
          {submitting ? 'Signing in…' : 'Sign in'}
        </button>
      </form>
    </AuthFrame>
  );
}

export function RegisterPage() {
  const { user, sessionError, signUp } = useAuth();
  const navigate = useNavigate();
  const [form, setForm] = useState({
    fullName: '',
    userName: '',
    email: '',
    password: '',
    confirmPassword: '',
  });
  const [error, setError] = useState('');
  const [submitting, setSubmitting] = useState(false);

  if (user) return <Navigate to="/dashboard" replace />;

  const update = (key) => (event) => setForm((current) => ({ ...current, [key]: event.target.value }));
  const submit = async (event) => {
    event.preventDefault();
    setError('');
    if (form.password !== form.confirmPassword) {
      setError('Passwords do not match.');
      return;
    }

    setSubmitting(true);
    try {
      await signUp(form);
      navigate('/dashboard', { replace: true });
    } catch (requestError) {
      setError(getApiErrorMessage(requestError, 'Registration failed. Review the submitted details.'));
    } finally {
      setSubmitting(false);
    }
  };

  return (
    <AuthFrame
      title="Create an account"
      description="Public registration creates a Participant account. Organiser access must be assigned by a Super Admin."
      footer={<>Already registered? <Link className="font-semibold text-indigo-700 hover:underline" to="/login">Sign in</Link></>}
    >
      <form className="space-y-4" onSubmit={submit}>
        <FormError>{error || sessionError}</FormError>
        <Field label="Full name" value={form.fullName} onChange={update('fullName')} autoComplete="name" />
        <Field label="Username" value={form.userName} onChange={update('userName')} autoComplete="username" minLength={2} maxLength={256} />
        <Field label="Email" type="email" value={form.email} onChange={update('email')} autoComplete="email" />
        <Field label="Password" type="password" value={form.password} onChange={update('password')} autoComplete="new-password" minLength={6} />
        <Field label="Confirm password" type="password" value={form.confirmPassword} onChange={update('confirmPassword')} autoComplete="new-password" minLength={6} />
        <button
          type="submit"
          disabled={submitting}
          className="w-full rounded-lg bg-indigo-600 px-4 py-2.5 font-semibold text-white hover:bg-indigo-700 disabled:cursor-not-allowed disabled:opacity-60"
        >
          {submitting ? 'Creating account…' : 'Create account'}
        </button>
      </form>
    </AuthFrame>
  );
}

export function ForgotPasswordPage() {
  const [email, setEmail] = useState('');
  const [error, setError] = useState('');
  const [sent, setSent] = useState(false);
  const [submitting, setSubmitting] = useState(false);

  const submit = async (event) => {
    event.preventDefault();
    setError('');
    setSubmitting(true);
    try {
      await requestPasswordReset(email);
      setSent(true);
    } catch (requestError) {
      setError(getApiErrorMessage(requestError, 'Could not request a password reset. Please try again.'));
    } finally {
      setSubmitting(false);
    }
  };

  return (
    <AuthFrame
      title="Reset your password"
      description="Enter your account email and we’ll send reset instructions if it is registered."
      footer={<Link className="font-semibold text-indigo-700 hover:underline" to="/login">Return to sign in</Link>}
    >
      {sent ? (
        <p role="status" className="rounded-lg border border-emerald-200 bg-emerald-50 px-3 py-2 text-sm text-emerald-800">
          If the email is registered, password reset instructions will be emailed shortly.
        </p>
      ) : (
        <form className="space-y-4" onSubmit={submit}>
          <FormError>{error}</FormError>
          <Field label="Email" type="email" value={email} onChange={(event) => setEmail(event.target.value)} autoComplete="email" />
          <button
            type="submit"
            disabled={submitting}
            className="w-full rounded-lg bg-indigo-600 px-4 py-2.5 font-semibold text-white hover:bg-indigo-700 disabled:cursor-not-allowed disabled:opacity-60"
          >
            {submitting ? 'Sending…' : 'Send reset instructions'}
          </button>
        </form>
      )}
    </AuthFrame>
  );
}

export function ResetPasswordPage() {
  const location = useLocation();
  const navigate = useNavigate();
  const resetDetails = parsePasswordResetFragment(location.hash);
  const [email, setEmail] = useState(() => resetDetails.email);
  const [token, setToken] = useState(() => resetDetails.token);
  const [newPassword, setNewPassword] = useState('');
  const [confirmNewPassword, setConfirmNewPassword] = useState('');
  const [error, setError] = useState('');
  const [success, setSuccess] = useState(false);
  const [submitting, setSubmitting] = useState(false);

  useEffect(() => {
    if (location.hash) {
      navigate(`${location.pathname}${location.search}`, { replace: true });
    }
  }, [location.hash, location.pathname, location.search, navigate]);

  const submit = async (event) => {
    event.preventDefault();
    setError('');
    if (!token || !email) {
      setError('The reset link is incomplete. Request a new password reset email.');
      return;
    }
    if (newPassword !== confirmNewPassword) {
      setError('Passwords do not match.');
      return;
    }

    setSubmitting(true);
    try {
      await resetPassword({ email, token, newPassword, confirmNewPassword });
      setToken('');
      setSuccess(true);
      navigate('/reset-password', { replace: true });
    } catch (requestError) {
      setError(getApiErrorMessage(requestError, 'Could not reset your password. Request a new link and try again.'));
    } finally {
      setSubmitting(false);
    }
  };

  return (
    <AuthFrame
      title="Choose a new password"
      description="Enter and confirm your new password."
      footer={<Link className="font-semibold text-indigo-700 hover:underline" to="/login">Return to sign in</Link>}
    >
      {success ? (
        <p role="status" className="rounded-lg border border-emerald-200 bg-emerald-50 px-3 py-2 text-sm text-emerald-800">
          Your password has been reset. You can now sign in.
        </p>
      ) : (
        <form className="space-y-4" onSubmit={submit}>
          <FormError>{error}</FormError>
          <Field label="Email" type="email" value={email} onChange={(event) => setEmail(event.target.value)} autoComplete="email" />
          <Field label="New password" type="password" value={newPassword} onChange={(event) => setNewPassword(event.target.value)} autoComplete="new-password" minLength={6} />
          <Field label="Confirm new password" type="password" value={confirmNewPassword} onChange={(event) => setConfirmNewPassword(event.target.value)} autoComplete="new-password" minLength={6} />
          <button
            type="submit"
            disabled={submitting}
            className="w-full rounded-lg bg-indigo-600 px-4 py-2.5 font-semibold text-white hover:bg-indigo-700 disabled:cursor-not-allowed disabled:opacity-60"
          >
            {submitting ? 'Resetting…' : 'Reset password'}
          </button>
        </form>
      )}
    </AuthFrame>
  );
}
