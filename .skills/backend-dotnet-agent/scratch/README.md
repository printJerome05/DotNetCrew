# `backend-dotnet-agent` Private Scratchpad

Use this directory for temporary, pod-private backend design artifacts during active tasks:
- Draft OpenAPI / JSON payload schemas and `.http` request test collections
- Middleware pipeline ordering diagrams and AuthZ policy matrices
- `System.Threading.Channels` capacity & backpressure calculations
- DI lifetime dependency graphs before refactoring `Singleton` / `Scoped` boundaries

**Hygiene Rule:** Never place temporary scratch files inside the user's application projects, and clean up ephemeral test fixtures once work is verified.
