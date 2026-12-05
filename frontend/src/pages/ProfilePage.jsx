import { useEffect, useState } from 'react';
import { useAuth } from '../auth/AuthContext';
import { formatDateTime, InlineError, LoadingState, PageHeading } from '../components/Ui';
import { getApiErrorMessage } from '../services/api';
import * as authService from '../services/authService';

export default function ProfilePage() {
  const { updateProfile } = useAuth();
  const [profile, setProfile] = useState(null);
  const [fullName, setFullName] = useState('');
  const [loading, setLoading] = useState(true);
  const [saving, setSaving] = useState(false);
  const [error, setError] = useState('');
  const [message, setMessage] = useState('');

  useEffect(() => {
    let active = true;
    authService.getCurrentUser()
      .then((result) => {
        if (active) {
          setProfile(result);
          setFullName(result.fullName);
        }
      })
      .catch((requestError) => {
        if (active) setError(getApiErrorMessage(requestError, 'Could not load your profile.'));
      })
      .finally(() => {
        if (active) setLoading(false);
      });

    return () => { active = false; };
  }, []);

  const submit = async (event) => {
    event.preventDefault();
    setSaving(true);
    setError('');
    setMessage('');
    try {
      const updatedProfile = await updateProfile({ fullName });
      setProfile(updatedProfile);
      setFullName(updatedProfile.fullName);
      setMessage('Your profile was updated.');
    } catch (requestError) {
      setError(getApiErrorMessage(requestError, 'Could not update your profile.'));
    } finally {
      setSaving(false);
    }
  };

  return (
    <section>
      <PageHeading title="My profile" description="Review your account details and update your name." />
      <InlineError>{error}</InlineError>
      {message && <p role="status" className="mb-4 rounded-lg bg-emerald-50 px-4 py-3 text-sm text-emerald-800">{message}</p>}
      {loading ? <LoadingState label="Loading your profile…" /> : profile && (
        <div className="max-w-2xl rounded-xl border border-slate-200 bg-white p-6">
          <form onSubmit={submit} className="space-y-5">
            <label className="block text-sm font-medium text-slate-700">
              Full name
              <input
                className="mt-1 w-full rounded-lg border border-slate-300 px-3 py-2 text-slate-900"
                value={fullName}
                onChange={(event) => setFullName(event.target.value)}
                required
                minLength={2}
                maxLength={100}
                autoComplete="name"
              />
            </label>
            <dl className="grid gap-4 text-sm sm:grid-cols-2">
              <div>
                <dt className="font-medium text-slate-500">Username</dt>
                <dd className="mt-1">{profile.userName}</dd>
              </div>
              <div>
                <dt className="font-medium text-slate-500">Email</dt>
                <dd className="mt-1">{profile.email}</dd>
              </div>
              <div>
                <dt className="font-medium text-slate-500">Role</dt>
                <dd className="mt-1">{profile.roles.join(', ')}</dd>
              </div>
              <div>
                <dt className="font-medium text-slate-500">Account status</dt>
                <dd className="mt-1">{profile.isActive ? 'Active' : 'Inactive'}</dd>
              </div>
              <div>
                <dt className="font-medium text-slate-500">Member since</dt>
                <dd className="mt-1">{formatDateTime(profile.createdAt)}</dd>
              </div>
            </dl>
            <button
              type="submit"
              disabled={saving || fullName.trim().length < 2}
              className="rounded-lg bg-indigo-600 px-4 py-2.5 text-sm font-semibold text-white hover:bg-indigo-700 disabled:cursor-not-allowed disabled:opacity-50"
            >
              {saving ? 'Saving…' : 'Save profile'}
            </button>
          </form>
        </div>
      )}
    </section>
  );
}
