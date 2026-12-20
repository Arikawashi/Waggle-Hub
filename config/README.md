# config

- `version.json`: the one place the version lives. `version` is Waggle Hub's, `engineVersion` is Waggle Engine's
  (the engine's own `VersionID` stays the upstream version it started from), `channel` is Stable, Beta
  or Developer, and `label` is what the app shows. The hub build (`hub\build.ps1`) and the release builder
  (`scripts\release\Build-PublicRelease.ps1`) read it; nothing else needs changing for a new version.
