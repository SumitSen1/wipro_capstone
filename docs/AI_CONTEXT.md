# Event Management System — AI Context

## Architecture

- Backend: .NET 10 solution in `backend/EventManagementSystem.slnx`, split into Domain, Application, Infrastructure, API, and Tests projects.
- Domain contains Identity user, event, category, booking, attendance, and notification entities plus event/booking/notification/role enums.
- Application contains DTOs, service interfaces, and auth/JWT services. Infrastructure contains EF Core `ApplicationDbContext`, persistence-backed event/category/booking/attendance/notification services, a MailKit SMTP sender, a startup seeder, and migrations. The API hosts controllers, JWT/Identity setup, a reminder worker, CORS, OpenAPI, and exception middleware.
- Data access is currently direct EF Core through `ApplicationDbContext`; no repository implementation exists despite README references to repositories.
- Database provider defaults to SQLite (`eventmanagement.db`) only in Development; other environments require explicit provider and connection-string configuration. An initial SQLite migration is present.
- Relationships: category → events; organiser/user → events; event → bookings; user → bookings/notifications; booking → optional one-to-one attendance. Event deletion cascades to bookings; category and organiser deletion are restricted.
- Frontend is a React 18/Vite/Tailwind SPA using React Router and Axios. The shared API client uses `/api` (or `VITE_API_URL`), attaches the localStorage JWT, and clears expired sessions on HTTP 401. Vite proxies `/api` to `http://localhost:5000`.

## Important files

- `backend/EventManagement.API/Program.cs` — service registration, database/Identity/JWT configuration, migration seeding, and middleware pipeline.
- `backend/EventManagement.API/Security/JwtSecurityStampValidator.cs` — verifies each JWT against the current active account and Identity security stamp.
- `backend/EventManagement.API/Controllers/` — Auth, Events, Categories, Bookings, Notifications, Attendance, Admin, Reports, and Health endpoints.
- `backend/EventManagement.API/BackgroundServices/EventReminderBackgroundService.cs` — schedules in-app reminders.
- `backend/EventManagement.API/Middleware/ExceptionMiddleware.cs` — exception-to-HTTP response mapping.
- `backend/EventManagement.Application/Services/` — auth and JWT logic.
- `backend/EventManagement.Application/Interfaces/IEmailSender.cs` and `backend/EventManagement.Infrastructure/Services/SmtpEmailSender.cs` — email contract and Gmail-compatible STARTTLS implementation.
- `backend/EventManagement.Infrastructure/Services/` — EF-backed event, booking, category, attendance, notification, user-administration, and reporting logic.
- `backend/EventManagement.Infrastructure/Data/ApplicationDbContext.cs` — EF Core schema and relationships.
- `backend/EventManagement.Infrastructure/Data/DbInitializer.cs` — migration and seed data setup.
- `backend/EventManagement.Infrastructure/Migrations/` — initial schema, booking uniqueness, and notification reminder migrations plus model snapshot.
- `backend/EventManagement.Tests/` — auth tests and SQLite booking, notification, and attendance integration tests.
- `backend/EventManagement.Tests/EventAuthorizationTests.cs` — verifies restrictions on non-published event details and private event queries.
- `backend/EventManagement.Tests/UserAdministrationServiceTests.cs` and `ReportingServiceTests.cs` — SQLite-backed JWT invalidation, administration, and aggregate-report tests.
- `frontend/src/auth/*.test.js` — Node built-in tests for route authorization, safe redirects, and reset-link fragments.
- `frontend/src/AppRouter.jsx` — public/protected routes and role route groups; `frontend/src/auth/` — session state and role guards.
- `frontend/src/pages/AuthPages.jsx` — login and participant registration; `frontend/src/components/AppShell.jsx` — role-aware navigation.
- `frontend/src/services/` — shared Axios client and API-specific auth, event, category, booking, notification, attendance, admin, and reporting clients.
- `frontend/src/pages/ParticipantPages.jsx` — event browse/details, booking history, notifications, and participant attendance history.
- `frontend/src/pages/OrganiserPages.jsx` — organiser event workflows, booking roster/waitlist actions, attendance, Super Admin user/role management, and aggregate reports.
- `frontend/src/App.jsx` — existing API health dashboard, still available at `/health`.
- `README.md` — setup and project-phase claims; parts of its architecture/feature claims are ahead of the actual implementation.

## Implemented

- ASP.NET Core Identity registration/login/profile/password endpoints and JWT creation with role claims. Registration persists full name, unique username, email, active status, creation time, and an Identity-hashed password in the existing Identity user table; older clients that omit username continue to use email as username.
- Forgot-password sends an Identity reset token in an email through SMTP; the API keeps its generic response and never returns the token.
- Reset links carry email/token in the URL fragment so the token is not sent to frontend access logs or referrers. The React reset form submits it to the existing reset endpoint and clears the fragment after success.
- Role definitions and startup seeding for roles and event categories; role-creation failures stop startup. Super Admin accounts are provisioned only through `BootstrapAdmin:Email` and `BootstrapAdmin:Password`.
- Public event list/details and organiser/admin event create/update/delete/publish/cancel service logic.
- Category list/details and admin create/delete service logic.
- Booking API for participant create/history/cancel operations, backed by capacity checks, waitlisting, duplicate prevention, cancellation, FIFO promotion, and in-app notification records.
- Serializable booking transactions and a filtered unique index prevent concurrent over-capacity and duplicate-active booking races; cancelled bookings can be re-created.
- Typed booking confirmation/cancellation, waitlist, event cancellation, event-at-capacity, and event reminder notifications, with user-scoped list/read/unread endpoints. Event organisers receive notifications for confirmed bookings, participant-confirmed cancellations, transitions to full capacity (including waitlist promotion), and Super Admin event cancellations; participant notifications remain unchanged.
- Automatic 24-hour and 1-hour reminders for confirmed participants, checked every five minutes and deduplicated by a filtered unique index.
- Attendance marking for confirmed bookings, participant attendance history, and organiser/admin event reports. The one-to-one Booking–Attendance relation enforces one record per booking.
- JWT login, automatic session restoration through `/api/auth/me`, participant registration, sign-out, role-protected routes, and role-aware workspace navigation. Public registration ignores unmodeled client role fields and assigns only `Participant`; registration fails and removes the incomplete account if that role cannot be assigned.
- JWTs are rejected after account status, role, or password changes rotate the Identity security stamp; validation checks the current user record on each authenticated request.
- Participant event browse/search/category filter/details, book-or-waitlist, booking cancellation/history, notification read operations, and attendance history.
- Organiser event dashboard and create/edit/publish/cancel/delete flows; confirmed participant attendance marking and per-event reports.
- Super Admin event management and per-event attendance reporting.
- Super Admin user search/pagination, account activation, and assignment of the existing `Participant`, `EventOrganiser`, or `SuperAdmin` roles through Identity role tables. Management requires an active SuperAdmin; self-changes and disabling/demoting the last active SuperAdmin are blocked.
- Organiser/Super Admin event booking roster with event-ownership checks; existing booking cancellation supports organiser waitlist management and FIFO promotion.
- Super Admin aggregate event and attendance reports, optionally filtered by event start date. Attendance summaries separate present, marked absent, and unmarked confirmed bookings.
- React Super Admin pages call the user/status/role and aggregate-report APIs and expose the existing supported roles. Role changes invalidate existing sessions, requiring sign-in to receive updated claims. Organisers can view event booking rosters and cancel confirmed or waitlisted bookings, refreshing attendance and roster data after cancellation.
- Existing API health dashboard remains available at `/health`.
- `GET /api/health` checks database connectivity and returns 503 when unavailable.

## API surface

- `GET /api/health`
- `POST /api/auth/register`, `/login`, `/logout`, `/forgot-password`, `/reset-password`, `/change-password`; `GET /api/auth/me`
- `GET /api/events`, `/api/events/{id}`; `POST /api/events`; `PUT`/`DELETE /api/events/{id}`; `PATCH /api/events/{id}/publish` and `/cancel`
- `GET /api/categories`, `/api/categories/{id}`; `POST /api/categories`; `DELETE /api/categories/{id}`
- `POST /api/bookings`; `GET /api/bookings/mine`; `DELETE /api/bookings/{id}`
- `GET /api/bookings/events/{eventId}` — organiser-owned event roster; Super Admin can access any event.
- `GET /api/admin/users` (optional search/activity filters and pagination); `PATCH /api/admin/users/{userId}/status`; `GET /api/admin/roles`; `PUT /api/admin/users/{userId}/roles` — Super Admin only.
- `GET /api/reports/events` and `GET /api/reports/attendance` (optional `FromDate`/`ToDate` filters) — Super Admin only.
- `GET /api/notifications`; `GET /api/notifications/unread-count`; `PATCH /api/notifications/{id}/read`; `PATCH /api/notifications/read-all`
- `PUT /api/attendance/events/{eventId}/bookings/{bookingId}`; `GET /api/attendance/mine`; `GET /api/attendance/events/{eventId}/report`

Attendance writes and per-event reports verify event ownership for organisers; SuperAdmin can access any event. Roster access has the same ownership restriction. Notification read operations are scoped to the authenticated user. Frontend routes are guarded by the exact backend role names `SuperAdmin`, `EventOrganiser`, and `Participant`.

## Incomplete or broken

- Real email delivery requires runtime environment variables `SMTP_HOST`, `SMTP_PORT` (587), `SMTP_USERNAME`, `SMTP_PASSWORD` (Gmail App Password), `SMTP_FROM_EMAIL`, `SMTP_FROM_NAME`, and `FRONTEND_BASE_URL`. No SMTP secret is stored in the repository; live Gmail delivery was not attempted.
- README describes a repository layer and richer frontend directories/features that are absent from the current tree. Its phase checklist also understates backend work already present.
- The checked-in initial migration uses SQLite-specific column types; SQL Server provider compatibility has not been verified despite the configurable provider.
- No tracked GitHub Actions, Azure deployment, Docker, or `.env` deployment configuration is present. Production configuration and secret provisioning must be supplied by the deployment environment.

## Current errors and next steps

- `dotnet test backend/EventManagement.Tests/EventManagement.Tests.csproj` passes 100 tests (5 SQL Server integration tests skipped because they require an external database), including Identity-backed registration persistence, duplicate email/username handling, password hashing, public-registration role restrictions, active-account checks, authorized role promotion, self-change protection, and bootstrap-account preservation.
- NuGet vulnerability audits for API and Infrastructure report no vulnerable packages with MailKit 4.17.0 and patched crypto pins `System.Security.Cryptography.Pkcs` / `System.Security.Cryptography.Xml` 10.0.13.
- `cd frontend && npm test` passes 4 Node built-in tests and `cd frontend && npm run build` succeeds. The admin role selector now includes all existing supported roles; browser checks for this selector change were not rerun.
- `npm audit` reports two moderate React Router advisories. Patched React Router 7.18.7 requires Node 20+, while this project environment is Node 18.19.1, so the major upgrade was not applied. The app has no SSR; its login return path rejects external, backslash, and encoded-separator redirects. Reassess the v7 upgrade after upgrading Node.
- `git diff --check` passes.
- `dotnet build backend/EventManagementSystem.slnx --configuration Release` succeeds with no warnings or errors.
- Manual full-stack smoke checks passed against an isolated temporary SQLite database: migrations/seeding, API health, participant registration/login/profile, CORS preflight, event browse/details/create/publish, confirmed booking, waitlisting, cancellation/promotion/history, notifications, and attendance. Participant-only restrictions returned 403; organiser and Super Admin operations succeeded.
- Browser UI checks passed for registration, login, session restoration after reload, logout, event browse/details, joining/cancelling a waitlist booking, booking history, notifications/read-all, organiser event/report pages, admin reports, and participant access denial.
- Integration used a temporary SQLite file; the configured application database was not modified and both test servers were stopped afterward. The frontend’s `/api` Vite proxy and configured CORS origin were verified.
- No automated HTTP integration test project exists yet.
- Frontend tests use Node's built-in runner and add no test dependencies; they cover role policy and security-sensitive URL parsing rather than component rendering.
- Each authenticated request now validates the JWT security stamp against Identity storage. Role, account-status, and password changes invalidate existing tokens immediately; this adds a database lookup per authenticated request.
- Production requires `Jwt:Key` (at least 32 UTF-8 bytes), `DatabaseProvider`, the matching `ConnectionStrings` entry, explicit `AllowedHosts`, and HTTPS `Cors:AllowedOrigins`. First-time provisioning also requires `BootstrapAdmin:Email` and `BootstrapAdmin:Password`; there are no embedded demo credentials or signing/database secrets.
- Migration and startup seeding failures now stop startup rather than being suppressed. `/api/health` checks database connectivity without revealing the environment.
- Before deployment, verify migrations against the chosen production database provider and provide production configuration/secrets, including the SMTP and frontend URL variables above. Configure the Gmail App Password through the runtime secret store; no live email delivery or deployment was performed.
