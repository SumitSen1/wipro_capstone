import assert from 'node:assert/strict';
import test from 'node:test';
import { getDashboardPath, hasAllowedRole, roleGroups } from './routeAccess.js';
import { parsePasswordResetFragment } from './passwordResetLink.js';
import { getSafeReturnPath } from './safeReturnPath.js';

test('role dashboards and access policy cover all three roles', () => {
  const cases = [
    ['Participant', '/participant'],
    ['EventOrganiser', '/organiser'],
    ['SuperAdmin', '/admin'],
  ];

  for (const [role, destination] of cases) {
    assert.equal(getDashboardPath([role]), destination);
    assert.equal(hasAllowedRole([role], [role]), true);
    assert.equal(hasAllowedRole([role], ['SuperAdmin']), role === 'SuperAdmin');
  }

  assert.equal(getDashboardPath([]), null);
});

test('role route groups grant only the intended participant, organiser, and admin access', () => {
  assert.deepEqual(roleGroups, {
    participant: ['Participant'],
    organiser: ['EventOrganiser'],
    eventManagement: ['EventOrganiser', 'SuperAdmin'],
    admin: ['SuperAdmin'],
  });

  const roles = ['Participant', 'EventOrganiser', 'SuperAdmin'];
  for (const role of roles) {
    assert.equal(hasAllowedRole([role], roleGroups.participant), role === 'Participant');
    assert.equal(hasAllowedRole([role], roleGroups.organiser), role === 'EventOrganiser');
    assert.equal(
      hasAllowedRole([role], roleGroups.eventManagement),
      role === 'EventOrganiser' || role === 'SuperAdmin',
    );
    assert.equal(hasAllowedRole([role], roleGroups.admin), role === 'SuperAdmin');
  }
});

test('return navigation rejects external, backslash, and encoded separator paths', () => {
  const origin = 'https://events.example.test';
  assert.equal(getSafeReturnPath('/organiser/events/42', origin), '/organiser/events/42');
  assert.equal(getSafeReturnPath('//attacker.example', origin), '/dashboard');
  assert.equal(getSafeReturnPath('/\\\\attacker.example', origin), '/dashboard');
  assert.equal(getSafeReturnPath('/%5c%5cattacker.example', origin), '/dashboard');
  assert.equal(getSafeReturnPath('/%255c%255cattacker.example', origin), '/dashboard');
  assert.equal(getSafeReturnPath('https://attacker.example', origin), '/dashboard');
});

test('reset token links keep email and token in the URL fragment', () => {
  const reset = parsePasswordResetFragment(
    '#email=user%40example.test&token=one%2Btime%2Ftoken%3D',
  );
  assert.deepEqual(reset, { email: 'user@example.test', token: 'one+time/token=' });
});
