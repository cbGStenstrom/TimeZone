# TimeZone Release Notes

This document tracks all published releases of TimeZone and provides a history of:

- New Features
- Enhancements
- Bug Fixes
- Security Improvements
- Database Changes
- Breaking Changes

---

# Release Numbering

TimeZone uses semantic versioning:

```text
MAJOR.MINOR.PATCH
```

Examples:

```text
1.0.0
1.1.0
1.1.1
2.0.0
```

Definitions:

| Version Component | Meaning |
|------------------|----------|
| MAJOR | Breaking changes or significant new functionality |
| MINOR | New features and enhancements |
| PATCH | Bug fixes and minor improvements |

---

# Upcoming Release

## TimeZone 1.0.0

### Status

In Development

### Release Type

Initial Public Release

---

### Goals

- Productize existing application
- Deploy to IIS
- Document installation process
- Document upgrade process
- Establish architectural standards
- Stabilize existing feature set

---

### New Features

#### TZ-001

Externalized Configuration

- Connection strings retrieved from configuration
- Environment-specific configuration support
- Removal of hard-coded configuration dependencies

---

#### TZ-002

IIS Deployment Support

- IIS deployment documentation
- Application Pool configuration guidance
- Publish workflow documentation

---

#### TZ-003

Installation Guide

- SQL Server installation guidance
- IIS installation guidance
- First-time setup instructions

---

#### TZ-004

Upgrade Process

- Upgrade documentation
- Rollback procedures
- Backup requirements

---

#### FEAT-026

Workflow Support - Time Entry and Start Work Step (slice 6)

- Time entry editors, Start Work and End Work show a Workflow Step dropdown only when the Activity's type has a workflow
- The dropdown lists the workflow steps in order and is preselected to the Activity's current step; any step may be chosen
- The step change is saved with the time entry in one transaction and recorded in the step history with the linked time entry
- A step that does not belong to the Activity type's workflow is rejected
- Database: uses the workflow tables added earlier in FEAT-026 (see the Upgrade Guide)

---

#### FEAT-029

Activity Type Categories

- New Type Category Manager (Settings > Type Category Mgr) to add, rename and delete Activity Categories; names are required and unique (case-insensitive)
- Each category row shows its Activity Type count and Activity count; Delete asks for confirmation, and instead shows a message when the category is still associated with an Activity Type or Activity
- Only one category row is editable at a time; switching rows with unsaved changes asks to Save, Discard or Cancel
- The Activity Type Manager grid has a Category column (between Name and Description) with an optional dropdown in edit mode; the Add New Type dialog is unchanged
- No categories are seeded and Activity Types may have no category
- Database: new `ActivityCategories` table and nullable `WorkItemTypes.CategoryId` (see Database Changes)

---

#### FEAT-030

Show Workflow Step in Work Item Manager Grid

- The Work Item Manager grid's Review and Open columns are replaced by a single Status column (between Title and Billable)
- Status shows the Activity's current workflow step name; it is empty when the Activity has no workflow
- The Status column is sortable like the other grid columns; the step comes from the existing grid query, so there are no extra lookups
- The Open/In Review quick filter and the Activity's open and review flags are unchanged
- Database: none

---

#### FEAT-032

Activity Menu Item Definitions with Visibility Rules

- The activity actions popup (built on the generic popup from FEAT-028) now appears on Recent Activity, Yesterday's Accomplishments, Activities In Review and the Work Item Manager grid; the old per-row play buttons on Yesterday's Accomplishments and Activities In Review are removed (View History and the Work Item Manager's existing buttons stay)
- Menu items are definitions (key, label, icon, visibility rule) owned by the Domain IActivityMenuService; every action re-checks its rule before running
- Menu items are definitions (key, label, icon, visibility rule) owned by the Domain `IActivityMenuService`; the UI only renders the visible ones and every action re-checks its rule before running
- Items shown depend on the category Kind and the workflow step role only (no `IsInReview` fallback, no step-name matching): Code + InReview shows Reactivate and Reactivate and Begin Work; Code + Queued shows Begin Work; Code + InProgress shows Resume Work and Submit PR; Meeting shows Attend; Stop Work is added for the running activity; View Notes always shows. Other Kinds, other roles and activities without a step show only View Notes
- Begin Work, Resume Work and Attend use the existing Start Work flow (including the Active Work Detected prompt); Reactivate moves the activity to an InProgress step (the user chooses when there are several); Reactivate and Begin Work presets that step on the Start Work entry so a cancelled prompt or dialog changes nothing
- Submit PR on a running activity asks for the accomplishment and whether to End Work or keep the time entry open, and moves the activity to the first InReview step in one save; on an idle activity it moves to the first InReview step and sets `IsInReview` with no prompt
- When the workflow has no step with the needed role an error is shown and nothing is changed; View Notes shows the activity's full note history- Saving an activity, or creating/starting/ending/updating a time entry, with a workflow step makes the step role authoritative over `IsInReview`
- Database: none

---

#### FEAT-031

Activity Category Kind

- Each Activity Category has a system-defined Kind chosen from a fixed list: Code, Meeting, TimeOff, Other; the category name stays free text
- The Type Category Manager has a Kind column and a Kind drop-down when adding or editing; Save is blocked until a Kind is chosen
- Existing categories keep no Kind and show "Not set" in the grid until a Kind is assigned
- New `IActivityCapabilityPolicy` is the only place that maps Kind to behavior; `SupportsSoftwareLifecycle(activity)` is true only when the activity's type's category Kind is Code, and false when the type, category or Kind is missing (fails closed, never infers from names)
- Adding a Kind later: add a row to `ActivityCategoryKinds` with a new Id in a SQL script, add the same Id to the `CategoryKind` enum, and map it in `ActivityCapabilityPolicy`
- Database: new `ActivityCategoryKinds` lookup and nullable `ActivityCategories.CategoryKindId` (see Database Changes)

---

#### TECH-112

Workflow Step Roles

- Workflow steps can be assigned one fixed role: Queued, In Progress, In Review, In Test, Done or Cancelled; unassigned remains available
- Role assignment is independent of the step name, and multiple steps may share a role
- Existing steps remain unassigned; multiple In Review role targets require explicit selection (one target for all activities in bulk reassignment), and the legacy name fallback remains when no role is assigned
- Database: new `WorkflowStepRoles` lookup and nullable `WorkflowSteps.WorkflowStepRoleId` foreign key (see Database Changes)

---

### Enhancements

#### Documentation Foundation

Added:

```text
ProductCharter.md
Architecture.md
Backlog.md
Installation.md
UpgradeGuide.md
ReleaseNotes.md
```

---

### Bug Fixes

None currently.

---

### Breaking Changes

None.

---

### Database Changes

FEAT-029: adds the `ActivityCategories` table and a nullable `WorkItemTypes.CategoryId` foreign key.
Publish the `TimeKeeper.Data` project, or run `TimeKeeper.Data\Scripts\029-ActivityCategories.sql`
(idempotent) against existing databases before running this version.

FEAT-031: adds the seeded `ActivityCategoryKinds` lookup (Code, Meeting, TimeOff, Other) and a nullable
`ActivityCategories.CategoryKindId` foreign key. Apply via schema compare (publish `TimeKeeper.Data`; note
schema compare does not seed data) or run `TimeKeeper.Data\Scripts\031-ActivityCategoryKinds.sql`
(idempotent, creates and seeds) before running this version.

TECH-112: adds the seeded `WorkflowStepRoles` lookup and nullable `WorkflowSteps.WorkflowStepRoleId`
foreign key. Publish the `TimeKeeper.Data` project, then run
`TimeKeeper.Data\Scripts\032-WorkflowStepRoles.sql` against the target database to create/update the
six system roles and add the column, foreign key and index. The script is idempotent, preserves step
assignments and user-defined lookup rows, and reports role-name conflicts instead of silently
overwriting them. Existing steps remain unassigned unless already explicitly assigned.

---

### Known Issues

#### BUG-001

Add Category (Project) capability missing from revised Category Manager.

Status:

```text
Planned for Version 1.1
```

---

#### BUG-002

Legacy Activity Manager and New Activity Manager currently coexist.

Status:

```text
Planned for Version 1.1
```

---

# Planned Release

## TimeZone 1.1.0

### Status

Planned

### Release Type

User Experience Release

---

### Goals

Improve usability and workflow efficiency.

---

### Planned Features

#### FEAT-001

Activity Number Support

Current:

```text
JCAM-7251 Blazor Custom Query UI Component
```

Future:

```text
Category Key: JCAM
Activity Number: 7251
Title: Blazor Custom Query UI Component
```

Display:

```text
JCAM-7251 Blazor Custom Query UI Component
```

---

#### FEAT-002

Submit For Review And Stop Work

New workflow option:

```text
Submit For Review & Stop Work
```

---

#### FEAT-003

Enhanced Activity Filtering

Support filtering by:

- Category
- Status
- Type
- Search Text
- Billable
- In Review

---

#### FEAT-004

Compact User Interface

Goals:

- Reduced spacing
- Higher information density
- Modernized visuals

---

### Bug Fixes

#### BUG-001

Restore Add Category functionality.

---

#### BUG-002

Retire legacy Activity Manager after new manager reaches feature parity.

---

### Breaking Changes

None anticipated.

---

# Planned Release

## TimeZone 1.2.0

### Status

Planned

### Release Type

Reporting Release

---

### Goals

Expand reporting and historical analysis capabilities.

---

### Planned Features

#### FEAT-005

Activity History

Display complete Time Entry history for an Activity.

---

#### FEAT-006

Dashboard Review Queue

Display all activities currently marked:

```text
In Review
```

---

#### FEAT-007

Weekly Summary Report

Display:

- Hours By Category
- Hours By Activity
- Weekly Totals

---

#### FEAT-008

Monthly Summary Report

Display:

- Category Totals
- Activity Totals
- Billable Totals
- Non-Billable Totals

---

### Breaking Changes

None anticipated.

---

# Planned Release

## TimeZone 2.0.0

### Status

Future

### Release Type

Multi-User Release

---

### Goals

Introduce enterprise-ready user and security features.

---

### Planned Features

#### FEAT-009

Role Management

Roles:

```text
SuperUser
Administrator
Developer
```

---

#### FEAT-010

User Administration

Capabilities:

- Create Users
- Disable Users
- Reset Passwords
- Assign Roles

---

#### FEAT-011

Authentication Modernization

Replace custom session authentication with:

- Cookie Authentication
- ClaimsPrincipal
- Authorization Policies

---

### Breaking Changes

Potential schema and authentication changes will be documented in detail before release.

---

# Hotfix Template

Use this section format for future patch releases.

## TimeZone X.Y.Z

### Release Date

YYYY-MM-DD

### Bug Fixes

- Description

### Enhancements

- Description

### Database Changes

- Description

### Breaking Changes

- Description

---

# Release Checklist

Before every release:

- [ ] Code reviewed
- [ ] Build succeeds
- [ ] Database deployment tested
- [ ] Installation guide reviewed
- [ ] Upgrade process tested
- [ ] Release notes updated
- [ ] Git tag created

---

# Support Matrix

| Version | Status |
|----------|----------|
| 1.0.x | Active Development |
| 1.1.x | Planned |
| 1.2.x | Planned |
| 2.0.x | Future |

---

# Change History

| Date | Description |
|--------|-------------|
| 2026-09-03 | Initial Release Notes document created |

### Deployment Milestone

Successfully deployed and validated TimeZone under IIS using SQL Server.

Validated Features:

- Login
- Dashboard
- Category Management
- Activity Management
- Time Tracking
- Reporting

Visual Studio is no longer required for application operation.
