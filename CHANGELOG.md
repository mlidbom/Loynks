# Changelog

## [Unreleased]

## [0.1.0-alpha] - 2026-12-17

### Added

- Find file paths, namespaces and C# declarations in text, including ambiguous matches and file positions.
- Watch multiple folders and Git worktrees, including nested repositories. Resolve saved links against the latest index.
- Scan messages asynchronously, receive change notifications and wait explicitly for indexing when needed.
- Reuse C# declarations across restarts by working-file content and report indexing issues separately.

This first preview targets .NET 11 on Windows. Install the single `Loynks` package from the [shared feed](https://nuget.deskmancer.com/index.json).
