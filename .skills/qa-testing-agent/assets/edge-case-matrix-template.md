# Edge-Case & Boundary Matrix Template (`qa-testing-agent`)

Use this matrix inside `.skills/qa-testing-agent/scratch/` before writing unit or integration tests so every domain defect class is covered deliberately.

| Input / Condition | Equivalence Class | Boundary / Edge Value | Expected Behavior | Test Layer (Unit / Integration / E2E) |
| :--- | :--- | :--- | :--- | :--- |
| String / Code | Null / Empty / Whitespace / MaxLen+1 | `""`, `"   "`, `null`/`Nothing`, 256 chars | Validation error (`400` / `ErrorProvider`) | Unit |
| Money / Quantity | Zero / Negative / High precision / Rounding | `0.00m`, `-0.01m`, `12.345m` (MidpointRounding) | Deterministic `Decimal` rule | Unit |
| Date / Time | Leap day / DST / Timezone / Month-end | `2024-02-29`, UTC vs local offset | Tested with `FakeTimeProvider` | Unit |
| Concurrency | Stale `ROWVERSION` / duplicate submit | 2 concurrent `PUT`/`POST` calls | `409 Conflict` / idempotent reply | Integration |
| AuthZ / Tenant | Anonymous / Wrong role / Cross-tenant ID | Tenant B requesting Tenant A ID | `401` / `403` / `404` | Integration |
| Legacy VB.NET | `DBNull.Value` / `Nothing` value types | Nullable DB column -> `0D` / `""` | Safe conversion with `Option Strict On` | Unit |
