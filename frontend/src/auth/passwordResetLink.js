export function parsePasswordResetFragment(hash) {
  const parameters = new URLSearchParams(hash.startsWith('#') ? hash.slice(1) : hash);
  return {
    email: parameters.get('email') || '',
    token: parameters.get('token') || '',
  };
}
