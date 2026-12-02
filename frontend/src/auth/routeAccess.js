const roleHome = {
  SuperAdmin: '/admin',
  EventOrganiser: '/organiser',
  Participant: '/participant',
};

export const roleGroups = {
  participant: ['Participant'],
  organiser: ['EventOrganiser'],
  eventManagement: ['EventOrganiser', 'SuperAdmin'],
  admin: ['SuperAdmin'],
};

export function getDashboardPath(roles) {
  const role = ['SuperAdmin', 'EventOrganiser', 'Participant']
    .find((candidate) => roles.includes(candidate));
  return role ? roleHome[role] : null;
}

export function hasAllowedRole(userRoles, allowedRoles) {
  return !allowedRoles || allowedRoles.some((role) => userRoles.includes(role));
}
