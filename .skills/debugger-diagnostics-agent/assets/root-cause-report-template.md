# Forensic Root-Cause Investigation Report

> **Template Usage:** Copy or populate this structure when delivering a root-cause analysis to the user or handing off a verified diagnosis in `@orchestrator.md` Mode 3.

---

## 1. Forensic Root-Cause Summary
- **Incident / Symptom:** `[Brief description of crash, hang, leak, or wrong runtime output]`
- **Failure Classification:** `[Async/Deadlock | GDI+/Memory Leak | Assembly Binding/Bitness | IIS Startup | EF Core Tracking/Concurrency | VB.NET Cast/DBNull]`
- **Target Runtime & Host:** `[e.g., VB.NET WinForms on .NET Framework 4.8 (x86) | C# ASP.NET Core on .NET 8.0 (IIS InProcess)]`
- **Innermost Exception:** `[Exact Exception Type + Message]`
- **Confirmed Root Cause:** `[file.cs / file.vb](file:///absolute/path/to/file#L10-L25) -- [1-2 sentence mechanical explanation of WHY the failure occurs]`

---

## 2. Hypothesis Matrix & Falsified Suspects

| Rank | Candidate Hypothesis | Evidence Checked | Verdict |
| :--- | :--- | :--- | :--- |
| **H1** | `[Confirmed root-cause hypothesis]` | `[Exact code path, log trace, or config property]` | **CONFIRMED** |
| **H2** | `[Plausible alternative suspect]` | `[Why objective evidence ruled this out]` | Ruled Out |

---

## 3. Exact Call-Chain / Thread / Lifetime Timeline
1. **Entry Point (`[Thread / Request]`):** `[e.g., User clicks btnSave on WinForms UI Thread (WindowsFormsSynchronizationContext captured)]`
2. **Intermediate State:** `[e.g., Sync wrapper calls InvoiceService.PostAsync().Result, blocking UI message pump]`
3. **Failure Trigger:** `[e.g., HttpClient await completes and posts continuation to blocked WindowsFormsSynchronizationContext -> permanent mutual wait]`

---

## 4. Minimal Reproduction Proof (Red -> Green)
- **Reproduction Method:** `[Unit test name / scratch repro script / CLI invocation]`
- **Before Fix (Red):** `[Exact failing exception or timeout output]`
- **After Fix (Green):** `[Exact passing test + build output]`

---

## 5. Surgical Remediation & Candidate Lessons
- **Files Modified (or Recommended Patch for Owning Pod):**
  - `[file.cs](file:///absolute/path/to/file.cs)` -- `[Summary of surgical change]`
- **Candidate Lessons (for `memory/distilled-rules.md`):**
  - `[0-3 concise, reusable cause-and-effect lessons discovered during this investigation]`
