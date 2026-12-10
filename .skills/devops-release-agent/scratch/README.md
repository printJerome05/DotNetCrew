# `devops-release-agent` Private Scratch Workspace

This directory is the **isolated engineering sandbox** for `devops-release-agent`.

## Permitted Uses
- Draft and dry-run GitHub Actions / Azure DevOps pipeline YAML files before placing them in `.github/workflows/` or `build/`.
- Prototype multi-stage `Dockerfile` builds, `.pubxml` publish profiles, `Directory.Build.props`, and `Directory.Packages.props` migrations.
- Save JSON readiness reports emitted by `../scripts/Test-ReleaseReadiness.ps1` and draft production deployment / rollback runbooks using `../assets/release-readiness-checklist.md`.

Keep experimental build manifests inside `./scratch/` until validated, and remove obsolete temporary files once a release pipeline is finalized.
