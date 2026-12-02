export function getSafeReturnPath(candidate, origin = window.location.origin) {
  if (
    typeof candidate !== 'string'
    || !candidate.startsWith('/')
    || candidate.startsWith('//')
    || /[\\\u0000-\u001f]/.test(candidate)
  ) {
    return '/dashboard';
  }

  try {
    let decodedCandidate = candidate;
    for (let attempt = 0; attempt < 2; attempt += 1) {
      decodedCandidate = decodeURIComponent(decodedCandidate);
      if (decodedCandidate.startsWith('//') || decodedCandidate.includes('\\')) {
        return '/dashboard';
      }
    }

    const destination = new URL(candidate, origin);
    if (destination.origin !== origin) return '/dashboard';
    return `${destination.pathname}${destination.search}${destination.hash}`;
  } catch {
    return '/dashboard';
  }
}
