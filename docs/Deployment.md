# TimeZone Deployment Guide

**Product:** TimeZone - Personal Time Tracker for Software Developers

**Version:** 1.0

**Last Updated:** September 2026

---

# Purpose

This document defines the deployment architecture, deployment process, and operational standards for TimeZone.

The objectives are:

- Consistent deployments
- Repeatable deployments
- Minimal downtime
- Preservation of user data
- Simplified upgrades

---

# Deployment Architecture

## Logical Architecture

```text
+-------------------+
|     Browser       |
+----------+--------+
           |
           v
+-------------------+
|    IIS Website    |
+----------+--------+
           |
           v
+-------------------+
|  Blazor Server    |
|  TimeZone App     |
+----------+--------+
           |
           v
+-------------------+
|   SQL Server      |
|   TimeZone DB     |
+-------------------+
```

---

# Supported Environments

## Development

```text
Developer Workstation

Visual Studio

Local IIS (Optional)

SQL Server Express
```

---

## Production

```text
Windows Server

IIS

ASP.NET Core Hosting Bundle

SQL Server
```

---

# Deployment Model

TimeZone uses:

```text
Folder Deployment
```

published from:

```text
Visual Studio
```

to:

```text
IIS Hosted Site
```

---

# Recommended Folder Structure

```text
C:\Applications
│
└── TimeZone
    │
    ├── Current
    │
    ├── Releases
    │   ├── 1.0.0
    │   ├── 1.1.0
    │   └── 1.2.0
    │
    ├── Backups
    │   ├── Database
    │   └── Application
    │
    ├── Logs
    │
    └── Scripts
```

---

# Deployment Strategy

## Current Version Folder

IIS should point to:

```text
C:\Applications\TimeZone\Current
```

The Current folder contains the active release.

---

## Release Folder

Each deployed version should be archived.

Example:

```text
C:\Applications\TimeZone\Releases\1.0.0

C:\Applications\TimeZone\Releases\1.1.0
```

This supports rollback scenarios.

---

# IIS Configuration

## Website

Recommended name:

```text
TimeZone
```

---

## Application Pool

Recommended name:

```text
TimeZoneAppPool
```

---

## Application Pool Settings

### .NET CLR Version

```text
No Managed Code
```

---

### Pipeline Mode

```text
Integrated
```

---

### Start Mode

```text
AlwaysRunning
```

Recommended for production systems.

---

### Idle Timeout

Recommended:

```text
0
```

(disabled)

This avoids unnecessary application restarts.

---

# Publish Profile Standards

## Profile Name

Recommended:

```text
TimeZone_LocalIIS
```

---

## Publish Method

```text
Folder
```

---

## Target Folder

```text
C:\Applications\TimeZone\Current
```

---

# Application Configuration

Configuration values should be stored in:

```text
appsettings.json
```

and

```text
appsettings.Development.json
```

Do not hard-code:

- Connection Strings
- Environment Values
- Paths

---

## Example Configuration

```json
{
  "ConnectionStrings": {
    "TimeKeeperDB": "Server=localhost;Database=TimeZone;Trusted_Connection=True;TrustServerCertificate=True;"
  }
}
```

---

# Activity Insights (GPT) Configuration

`ActivityInsightService` (FEAT-025) calls an OpenAI-compatible chat completions API. The
default is GitHub Models (`https://models.github.ai/inference/chat/completions`, model
`openai/gpt-4o-mini`). The API token is a secret: **never put it in `appsettings.json`, source
control, or logs.**

## Settings (`ActivityInsight` section)

| Setting | Default | Notes |
|---------|---------|-------|
| `Enabled` | `true` | `false` disables all calls. |
| `Endpoint` | GitHub Models URL | Change to switch provider. |
| `Model` | `openai/gpt-4o-mini` | Model or Azure deployment name. |
| `ApiKey` | none | Secret. See below. |
| `AuthStyle` | `Bearer` | `ApiKeyHeader` sends the key in `ApiKeyHeaderName` (`api-key`) for Azure OpenAI. |
| `TimeoutSeconds` / `MaxRetries` | `30` / `1` | Retries apply to HTTP 429, 5xx and connection errors. |
| `MaxOutputTokens` / `Temperature` | `1000` / `0.2` | |
| `MaxWorkItems` / `MaxAccomplishments` | `15` / `20` | Caps on prompt size. |
| `IncludeAccomplishments` | `false` | Opt-in. When `false`, accomplishment free text is never sent. |
| `NonWorkActivityTypeNames` | `PTO`, `Holiday` | Activity types ignored when finding the previous workday. |

## Supplying the token

GitHub Models needs a GitHub personal access token with the `models` permission. GitHub Models
has free-tier rate limits; a 429 yields a failed (non-throwing) insight result.

Development (User Secrets):

```text
dotnet user-secrets set "ActivityInsight:ApiKey" "<token>" --project TimeKeeper.App
```

Local install (per-user environment variable, double underscore maps to the section):

```text
setx ActivityInsight__ApiKey "<token>"
```

Restart the application after changing it. Without a key, insights return a failed result
and no request is made.

## Switching provider

Change only settings, for example OpenAI: `Endpoint` =
`https://api.openai.com/v1/chat/completions`, `Model` = `gpt-4o-mini`. Azure OpenAI: `Endpoint` =
`https://<resource>.openai.azure.com/openai/deployments/<deployment>/chat/completions?api-version=<version>`,
`AuthStyle` = `ApiKeyHeader`.

---

# Deployment Procedure

## Step 1

Review release notes.

Reference:

```text
docs/ReleaseNotes.md
```

---

## Step 2

Backup database.

Example:

```text
TimeZone_YYYYMMDD.bak
```

---

## Step 3

Backup application files.

Copy:

```text
Current
```

to:

```text
Backups\Application
```

---

## Step 4

Stop IIS Website.

```text
TimeZone
```

---

## Step 5

Stop Application Pool.

```text
TimeZoneAppPool
```

---

## Step 6

Deploy database updates.

For Activity Types (FEAT-018), run `TimeKeeper.Data/Scripts/Deploy-018.ps1`
against an existing target database (empty for a fresh install). It runs the
bootstrap before publishing the built DACPAC. Direct DACPAC publishing to
populated legacy data requires prior bootstrap; the bootstrap alone does not
install the foreign key. See [Activity Types in the Upgrade Guide](UpgradeGuide.md#activity-types-feat-018)
for the command, legacy-data diagnostics, and preservation checks.

Methods:

```text
SQL Script

or

Database Project Publish
```

---

## Step 7

Publish application.

Target:

```text
Current
```

folder.

---

## Step 8

Start Application Pool.

---

## Step 9

Start IIS Website.

---

## Step 10

Perform validation testing.

---

# Release Validation Checklist

## Application

- [ ] Site starts successfully
- [ ] Login page loads
- [ ] Dashboard loads
- [ ] Navigation works

---

## Database

- [ ] Database reachable
- [ ] Categories load
- [ ] Activities load
- [ ] Time Entries load

---

## Time Tracking

- [ ] Start Work
- [ ] Save Changes
- [ ] Stop Work
- [ ] Submit For Review

---

## Reporting

- [ ] Dashboard metrics populate
- [ ] Reports execute successfully

---

# Logging Strategy

## Current State

Minimal logging.

---

## Future State

Implement:

```text
ILogger

Structured Logging

Serilog (Optional)
```

---

## Log Folder

Recommended:

```text
C:\Applications\TimeZone\Logs
```

---

# Security Considerations

## Database

Use:

```text
Integrated Security
```

when possible.

---

## Passwords

Passwords must:

- Never be stored in plain text.
- Always be hashed.

Current password hashing implementation satisfies this requirement.

---

## File Permissions

Application Pool identity should have:

```text
Read

Execute
```

permissions on deployment folders.

---

# Backup Strategy

## Database

Frequency:

```text
Daily
```

minimum.

Recommended retention:

```text
30 Days
```

---

## Application Files

Backup before:

- Deployments
- Upgrades
- Major configuration changes

---

# Rollback Strategy

If deployment fails:

1. Stop IIS Site.
2. Restore previous application version.
3. Restore database backup.
4. Restart IIS.
5. Verify system operation.

Reference:

```text
docs/UpgradeGuide.md
```

---

# Recommended Release Workflow

```text
GitHub

    ↓

Feature Branch

    ↓

Testing

    ↓

Release Tag

    ↓

Publish

    ↓

Validation

    ↓

Production
```

---

# Version Management

## Release Tags

Recommended:

```text
v1.0.0

v1.1.0

v1.2.0
```

---

## Branch Strategy

```text
main

feature/*

release/*
```

Examples:

```text
feature/activity-number

feature/history-report

release/1.1.0
```

---

# Disaster Recovery

In the event of catastrophic failure:

1. Restore database backup.
2. Restore latest application backup.
3. Verify configuration.
4. Restart IIS.
5. Validate functionality.

---

# Operational Checklist

Before Deployment:

- [ ] Release Notes reviewed
- [ ] Database Backup completed
- [ ] Application Backup completed
- [ ] Database Script reviewed
- [ ] Application Build validated

After Deployment:

- [ ] Login verified
- [ ] Dashboard verified
- [ ] Categories verified
- [ ] Activities verified
- [ ] Time Tracking verified
- [ ] Reports verified

---

# Future Enhancements

Planned improvements:

- Automated deployments
- Automated backups
- Health checks
- Monitoring dashboard
- Structured logging
- Automated database migrations

---

# Document History

| Version | Description |
|----------|-------------|
| 1.0 | Initial deployment guide |
