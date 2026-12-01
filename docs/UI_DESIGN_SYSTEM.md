# UI Design System

## Principles

Calm, data-dense enterprise UI: white surfaces on a cool light background, one accent per area, colour used for meaning (status, money, warnings) rather than decoration.
No gradients or glass effects beyond the card visual in the personal portal.

## Tokens (`src/app/globals.css`, exposed to Tailwind via `@theme inline`)

| Token | Value | Use |
|---|---|---|
| `--brand-primary` / `--primary` | `#2563EB` | primary actions, links, focus ring |
| `--brand-deep` | `#1E3A8A` | admin area accent, headings in exports |
| `--brand-teal` | `#0D9488` | company area accent family |
| `--brand-violet` | `#7C3AED` | personal area accent family |
| `--background` | `#F5F8FC` | page background |
| `--card` | `#FFFFFF` | surfaces |
| `--foreground` | `#0F172A` | text |
| `--muted-foreground` | `#64748B` | secondary text |
| `--border` | `#E2E8F0` | borders, table rules |
| `--tone-success/warning/danger/info/neutral/violet` (+ `-bg`) | | status badges and alerts |
| `--chart-1…5` | blue, teal, violet, amber, slate | chart series |
| `--radius` | `0.75rem` (sm/md/lg/xl/2xl scale derived) | consistent rounding |
| `--shadow-card`, `--shadow-raised` | very soft | cards; hover/raised elements |

### Area accents

`[data-area="admin"]` → `--area: #1E3A8A`, `[data-area="company"]` → `#0F766E`, `[data-area="personal"]` → `#6D28D9` (each with a matching `--area-soft`).
Sidebar active item, page eyebrow and KPI icons use `--area`, so the three panels are distinguishable at a glance while sharing every component.

## Typography

Vazirmatn variable font (bundled locally — no network fetch at build or runtime). Persian digits through `Intl.NumberFormat("fa-IR")`.
Serials, mobiles and reference numbers render in LTR islands (`dir="ltr"`, tabular figures) so digit groups never reverse.

## RTL

`<html lang="fa" dir="rtl">`; layout uses logical utilities (`ms/me/ps/pe`, `start/end`, `text-start`); the sidebar sits on the right; directional icons
are chosen for RTL (back = right arrow, next = left chevron; dropdown sub-menu chevrons flip with `rtl:`); dialogs/sheets open from the correct side; tables align numbers consistently; Radix `DirectionProvider` is set to RTL for menus/selects.
Time axes in charts run right-to-left (newest month on the left edge), matching reading direction.

## Dates and money

Jalali calendar everywhere in the UI (`Intl.DateTimeFormat("fa-IR-u-ca-persian")` + a custom Jalali date input that emits Gregorian `yyyy-MM-dd` to the API).
Money in Rial with grouping (`۳۶۰٬۳۷۰٬۰۰۰ ریال`). Unknown balances read "نامشخص".

## Components

shadcn/ui primitives (`components/ui`: button, input, select, dialog, alert-dialog, sheet, dropdown-menu, popover, tabs, table, badge, tooltip, switch, checkbox, skeleton, sonner…) plus:

* **DataTable** — server-side paging/sorting/filtering, column visibility, row selection + bulk-action bar, skeleton/empty/error states, card layout on small screens.
* **Status badges** — card status (صادرشده / فعال / مسدود موقت / منقضی / باطل‌شده), transaction status, SMS status, audit result.
* **SimulatedBadge** and the global **demo banner**.
* **KPI tile**, chart wrappers (area/bar/donut) with Persian tick formatting.
* **BenefitCardVisual** — masked card with holder, company, expiry, balance (personal portal and card detail).
* **LookupSelect** — async searchable picker that also resolves the label of a pre-selected id.
* **FormField**, Jalali date input, confirm dialog with optional/required reason.
* Print styles (`.no-print`, `.print-area`, `.print-only`) for report and serial print views.

## Responsive behaviour

Admin and company panels are desktop-first (collapsible sidebar on tablet, sheet navigation on mobile, tables switch to card rows).
The personal portal is mobile-first with a bottom navigation bar (verified at 390 px).
