# Contributing to ReMinder

## Branches
Branch from `main` using `<type>/<short-description>`, e.g. `feat/custom-snooze`.

## Commits
Use [Conventional Commits](https://www.conventionalcommits.org/) in English, imperative mood, no final period: `<type>(<scope>): <description>`.

- Types: `feat`, `fix`, `refactor`, `ui`, `chore`, `docs`, `style`, `perf`
- Scopes: `ui`, `viewmodel`, `scheduler`, `storage`, `toast`, `tray`, `audio`, `startup`

Keep commits atomic and buildable. Never commit `bin/`, `obj/`, `.vs/`, `publish/`, `*.user` or runtime data.

## Code style
- MVVM; no business logic in code-behind
- Modern C#: file-scoped namespaces, records where useful, nullable reference types
- Missing optional files (image, sound) must never crash the app
- No keyboard automation or Discord user tokens; Discord integration is limited to `discord://` URIs

## Pull requests
1. Run `dotnet build src/ReMinder/ReMinder.csproj -c Release`.
2. Test the change manually on Windows.
3. Open a PR against `main` explaining what changed and why, with screenshots for UI changes.
4. Wait for the Build workflow to pass.
