# Base44 → WPF Design Translation (Milestone 4)

Date: 2026-12-13
Status: Reference inspected in the signed-in Base44 editor preview. This document
records what was visible, the exact visual tokens measured from the live DOM, and
how each pattern maps to the existing WPF/MVVM application.

The Base44 project is a prototype and was not modified. The DocuTrack desktop
remains a WPF application; no web UI was copied into the repository.

## 1. What was inspected and what is accessible

All of the following screens were opened inside the signed-in editor preview
iframe (`preview--positive-docu-track-flow.base44.app`) and inspected with
computed styles, accessibility snapshots, and screenshots:

| Area | State | Accessible? |
|---|---|---|
| Dashboard | System overview, stat cards, pending queue, status bars, recent activity | Yes |
| User Management | List, search, role filter, Add User modal, Edit User modal, row actions | Yes |
| Categories | List, search, Add Category modal, Edit/Delete actions | Yes |
| Activity Logs | Search, type filter, recent activity table | Yes |
| Settings | Organization profile and "Roles and permissions" reference | Yes |
| Sidebar/shell | Section grouping, selected/unselected nav, demo user card | Yes |
| Status badges | Active / Inactive / Pending / Approved / Archived styles | Yes |
| Confirmation/empty/loading | The prototype toggles demo rows immediately; no real loading/error screens exist | Not applicable |

What is needed from the owner: nothing for the screens above. If a future
milestone depends on the Base44 Version Control, Approval, Archives, or Document
Registry screens, those still need to be inspected or exported; they are outside
Milestone 4.

The Base44 demo uses sample data and a simulated role selector. The real
application must use the server-validated role and department of the signed-in
account, not a client-side role selector.

## 2. Measured visual system

### Typography

| Token | Base44 value | WPF translation |
|---|---|---|
| Page/section heading | Manrope, 17px, 600, `#0e2744` | `Style.PageTitle` (26px, the established app scale) / `Style.SectionTitle` (16px); Manrope family with Segoe UI fallback |
| Body | Inter, 13–14px, 400 | `Style.Body`; Segoe UI fallback |
| Muted subtitle | 12px, `#64748b` | `Style.Muted` |
| Form label | 12px, 500, `#475569` | `Style.Label` |
| Table header | 11px, 600, uppercase, letter-spacing 0.55px, `#64748b` | `Style.DataGridColumnHeader` |
| Table cell | 14px, `#334155` | `Style.DataGridCell` |
| Modal title | 14px, 600, `#0e2744` | `Style.ModalTitle` |
| Modal subtitle | 11.5px, `#64748b` | `Style.ModalSubtitle` |

Fonts: Base44 loads Manrope and Inter. WPF uses the same visual weight and
spacing with `FontFamily="Manrope, Segoe UI"` for headings and Segoe UI for
body text, because the font files are not part of the approved repository.
Adding the two font files later is a drop-in change; no layout depends on them.

### Colour and surface

| Token | Base44 | WPF resource |
|---|---|---|
| Sidebar | `#0e2744` | `Brush.Primary` |
| App background | `#f6f7f9` | `Brush.Background` |
| Card/surface | `#ffffff` | `Brush.Surface` |
| Card border | `#e4e9f0` | `Brush.Border` |
| Card radius / padding | 8px / 20px | `Style.Card` |
| Card shadow | `0 1px 2px rgba(15,37,64,0.04)` | Soft `DropShadowEffect` |
| Primary text | `#172436` | `Brush.Text` |
| Muted text | `#64748b` | `Brush.TextMuted` |
| Primary action | `#0e2744`, hover `#17395f` | `Style.PrimaryButton` |
| Input border | `#e0e6ee`, focus `#3c6a99` | `Style.Input` |
| Table divider | `#eef2f7` / `#e4e9f0` | `Brush.Border` |

### Navigation

- Active item: `rgba(255,255,255,0.10)` background, white 13px/500 text, 6px radius.
- Inactive item: transparent, `#b3c7dc` text.
- Group labels: "Records" and "Administration".
- The WPF sidebar already uses the same information architecture. Milestone 4
  adds "User management" and "Categories" under the existing Administration
  group and keeps the account card at the bottom.

### Table pattern

- White rounded card, thin border, no grid verticals, horizontal row dividers.
- Sticky 11px uppercase headers.
- First column is a two-line identity cell (name over email) for users.
- Row actions are small ghost buttons, right aligned.
- Status is a pill badge, not plain text.
- Empty state is centered inside the table card.

### Modal pattern

- Full-window overlay `rgba(14,39,68,0.40)`.
- Centered 448px white card, 8px radius, thin border, large soft shadow.
- Header: 20px horizontal / 14px vertical padding, bottom border `#eef2f7`.
- Body: 20px horizontal / 16px vertical padding, 14px field gap.
- Footer: 20px horizontal / 12px vertical padding, top border, right-aligned
  Cancel + primary action.
- Inputs are 36px high, 6px radius, 13px text, 12px horizontal padding.
- Textarea is 76px high, 8px/12px padding.
- Close is a subtle "×" ghost button in the header.

WPF translation: a `Grid` overlay over the page with a centered `Border` of
`Width=448`, using the existing `IsEditorOpen` pattern already proven by the
Departments screen. This preserves keyboard focus, automation names, and
keyboard activation.

### Status badges

| State | Background | Border | Text |
|---|---|---|---|
| Active | `#ecfdf5` | `#a7f3d0` | `#047857` |
| Inactive | `#f1f5f9` | `#e2e8f0` | `#475569` |
| Pending Approval | `#fffbeb` | `#fde68a` | `#b45309` |
| Approved | `#ecfdf5` | `#a7f3d0` | `#047857` |
| Rejected | `#fef2f2` | `#fecaca` | `#b91c1c` |

WPF translation: a reusable `Style.StatusPill` plus `DataTrigger`s on the
status value, so the badge is implemented once and used by user/category rows.

## 3. Screen translation

### User Management

Base44 layout: page title "User Management", subtitle "Office accounts,
departments and assigned roles", primary "Add user", search box with role filter,
"Office accounts" section with an account count, and a five-column table:
Full name / Department / Assigned role / Account status / Actions.

WPF translation:

- Same header, toolbar, card, table, and pill styling.
- Identity cell shows full name over email.
- Department is an explicit column because it is required by the scope rules.
- Base44 shows one "Assigned role". The approved data model permits multiple
  department roles and explicitly requires that a user may hold multiple active
  roles in one department. The WPF editor therefore presents a compact
  role checklist inside the same 448px modal, labelled "Assigned roles".
  The list shows department roles, plus the system Super Admin role only for a
  system-scoped account. This is a functional requirement, not a visual
  redesign; the field styling and modal geometry stay identical.
- Add/Edit modal fields: Full name, Email, Department, Assigned roles, and
  (create only) Initial password. Department is a combo box with the
  departments the signed-in administrator may use.
- Row actions: Edit and Deactivate/Reactivate. Deactivation asks for
  confirmation through the existing Windows confirmation pattern. An
  administrative Reset password action is also offered because the approved
  backend exposes that operation; the Base44 sample data has no password flow.
- Empty, loading, and error states reuse the existing Departments screen
  patterns, which already match Base44's card/table geometry.

### Categories

Base44 layout: title "Categories", subtitle "Departmental filing categories
used in the registry", primary "Add category", search box, and a table with
Category name / Department / Description / Created by / Actions.

WPF translation:

- Same header/toolbar/table layout.
- Add/Edit modal fields: Category name, Department, Description. The
  description uses the 76px textarea.
- Delete uses a confirmation dialog, matching the existing department status
  confirmation; Base44 shows the action without a real persistence prompt.
- The list is scoped by the server: Super Admin sees all departments;
  department accounts see their own department only.
- Category mutation is a Department Admin responsibility. Super Admin has
  system-wide read visibility and cross-department user/role governance, but
  does not act as a department operational administrator. The WPF screen shows
  Add/Edit/Delete only for a Department Admin, and shows a short inline note for
  Super Admin explaining the scope. This follows the approved role
  descriptions and the "Super Admin cannot gain department operational access"
  security rule rather than the Base44 demo's simulated permissions.

### Shell and roles

- Navigation is built from the server-validated session, exactly as the current
  shell does; the Base44 demo role selector is intentionally not reproduced.
- Super Admin sees User Management. Department Admin also sees User Management
  for their own department. Categories are visible to any active department
  user (read-only outside Department Admin).
- No placeholder destination is added. Activity Logs remain a backend record in
  this milestone; a dedicated log screen is not added because it was not part
  of the Milestone 4 scope and the prototype's log data is simulated.

## 4. Permission translation

| Operation | Super Admin | Department Admin | Other department roles |
|---|---|---|---|
| List users | All departments | Own department | Denied |
| Create/edit users | All departments | Own department only | Denied |
| Assign Super Admin | Yes (must keep one active) | No | No |
| Assign department roles | Yes | Own department only | No |
| Change account status | All, except last active Super Admin | Own department, except self | No |
| Reset password | All | Own department | No |
| List categories | All departments | Own department | Own department |
| Create/edit/delete categories | No (system governance read-only) | Own department | No |

All of these rules are enforced by backend services/guards. Hiding a control is
never the authorization boundary.

## 5. Deliberate differences from the prototype

1. Real persistence, real server validation, no sample data.
2. Multiple department roles are supported because the approved model requires
   it; the prototype's single select is not sufficient.
3. Super Admin category access is read-only, per the approved role description.
4. The prototype's immediate row toggles are replaced by confirmation prompts
   and API calls.
5. Loading, empty, error, and disabled states are real WPF states, not
   prototype placeholders.
6. The prototype's client-side role selector is not reproduced; the signed-in
   account's server-validated roles determine navigation and API access.
7. An administrative password-reset action is exposed because the approved
   backend supports it; the prototype has no password flow.

## 6. Files that carry the translation

- `Desktop/DocuTrack.Desktop/Themes/Styles.xaml` — palette, typography, card,
  button, input, table, badge, and dialog styles.
- `Desktop/DocuTrack.Desktop/Views/UsersView.xaml` — user list and modal.
- `Desktop/DocuTrack.Desktop/Views/CategoriesView.xaml` — category list and modal.
- `Desktop/DocuTrack.Desktop/ViewModels/UsersViewModel.cs` and
  `CategoriesViewModel.cs` — state, commands, validation, and API calls.
- `Desktop/DocuTrack.Desktop/MainWindow.xaml` — Administration navigation and
  account card.
