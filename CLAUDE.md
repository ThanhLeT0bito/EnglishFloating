# CLAUDE.md — PteFloatingSentence (EnglishFloating)

Read and follow [AGENTS.md](AGENTS.md) on every task in this repository.

## Mandatory Guide Sync & Merge Double-Check

- **Feature / UI changes on any branch:** If you add a feature or change user-facing UI, labels, modes, or AI setup, update `docs/guide/` (`lessons.js`, `simulator.js`, `beginner.js`, `examples.js`, `keys.js`, `guide.js`) in the same branch. Mark unmerged features as `Preview` (`status = 1`) and always use `IDX` / `lessonIds`.
- **On every merge into `main`:** Always double-check `docs/guide/` — promote newly merged features from `Preview` (`1`) to `Available` (`0`), verify `Settings` navigation & Roadmap stages match `main`, update the reference commit in `docs/guide/guide.js`, and verify all lessons render cleanly in both VI and EN.
