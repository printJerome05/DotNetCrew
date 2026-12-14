## Summary
<!-- Briefly describe what this PR adds, fixes, or improves. -->

## Type of Change
- [ ] Bug fix (scanner, hook, installer, or rule correction)
- [ ] New specialist pod or major capability
- [ ] Rule / memory refinement (`distilled-rules.md` <= 120 lines)
- [ ] Documentation / CI / governance improvement

## Verification Checklist
- [ ] `python .skills/_shared/scripts/Validate-SkillFrontmatter.py --skills-root .skills` passes
- [ ] `python .skills/_shared/scripts/Compact-SkillMemory.py --skills-root .skills` passes with 0 issues
- [ ] All affected pod `testing/Run-PodSelfTest.ps1` scripts pass
- [ ] `powershell -NoProfile -ExecutionPolicy Bypass -File .skills/_shared/scripts/Test-RepoIntegrity.ps1` passes
- [ ] `powershell -NoProfile -ExecutionPolicy Bypass -File .skills/_shared/scripts/Test-StagedSecrets.ps1 -ScanRepo` passes
- [ ] No hardcoded local paths (`C:\Users\...`), real secrets, or `*-workspace/` files committed
