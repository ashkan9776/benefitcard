# Authorization

## Model

* **Roles** have a scope. System roles are granted directly (`UserSystemRoles`); company roles only via a `CompanyMembership`.
* **Permissions** are granular codes mapped to roles (`RolePermissions`), plus optional per-membership grants of company-scoped permissions (`MembershipPermissionGrants`).
* **Baseline**: every authenticated active user has `me.dashboard.read`, `me.cards.read`, `me.transactions.read`, `me.profile.update` — the data behind them is always the caller's own.

| Role | Scope | Permissions |
|---|---|---|
| `SYSTEM_ADMIN` | System | `companies.read/create/update`, `users.read/create/update/import`, `memberships.manage`, `roles.assign`, `cards.read/create/assign/status.update`, `transactions.read`, `reports.read/export`, `sms.send/read`, `audit.read`, `settings.manage`, `dashboard.read` |
| `COMPANY_OWNER` | Company | `company.dashboard.read`, `company.cards.read`, `company.members.read`, `company.transactions.read`, `company.reports.read`, `company.reports.export` |
| `COMPANY_MANAGER` | Company | same as owner |
| `EMPLOYEE` | Company | none (personal panel only) |
| _grant only_ | Company | `company.members.manage` — reserved; no default role has it |

Role definitions are seeded idempotently on every migrate (`ReferenceDataSeeder`) — code is the source of truth.

## Enforcement points

1. **Default deny** — a global `AuthorizeFilter`; only explicitly `[AllowAnonymous]` actions are public.
2. **Area policy** on the controller base class:
   * `AdminControllerBase` → `SystemAccess` (user holds a system role) + `AreaScope(System)`
   * `CompanyControllerBase` → `CompanyContext` (validated company context) + `AreaScope(Company)`
   * `PersonalControllerBase` → authenticated + `AreaScope(Personal)`
3. **Action permission** — `[HasPermission("cards.assign")]` etc. on every action, via a dynamic policy provider.
4. **Resource scope** — services derive the company/user from `IRequestContext`, never from the request. Client-supplied `companyId`/`userId` filters are honoured only in the admin area. Unknown or foreign ids return **404** (no existence oracle).
5. **Data scope** — EF global query filters (see ARCHITECTURE.md), default scope matches nothing.
6. **Escalation guards** — only System-scope roles can be assigned as system roles; only Company-scope permissions can be granted to memberships; an admin cannot demote themself or remove the last active admin; nobody can deactivate themself.

Every 403 is audited as `authorization.denied` with the endpoint and the missing requirement.

## Frontend

The web app mirrors permissions only to hide/disable UI (see FRONTEND_ARCHITECTURE.md). It is never a security boundary.
