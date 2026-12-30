# Project Rules — PteFloatingSentence (EnglishFloating)

## Mandatory Rule: Interactive Guide Synchronization (`docs/guide/`)

The bilingual interactive guide in `docs/guide/index.html` is a first-class deliverable of this repository. It must stay accurate and beginner-friendly across every feature branch and every merge into `main`.

### 1. On Every Feature or UI-Change Branch

Whenever a branch **adds a new user-facing feature**, **changes UI labels, controls, navigation, or modes**, or **changes AI provider / setup behavior**:

1. **Update `docs/guide/` in the same branch** before considering the task done:
   - `docs/guide/lessons.js`: add/update lesson steps (using `IDX` and `lessonIds` — never hardcode raw numeric indices).
   - `docs/guide/simulator.js`: keep Settings rail groups, page titles, button labels, and modes aligned with the actual WPF XAML (`SettingsWindow.xaml`, `FloatingWindow.xaml`, and the relevant `*Page.xaml`).
   - `docs/guide/beginner.js`: add/update `purposes` (🎯 Purpose & benefit + 🕒 When to use), `tips`, `goals`, and `lessonIntro()` routing.
   - `docs/guide/examples.js` & `docs/guide/keys.js`: update worked examples and provider guidance if inputs or AI providers changed.
   - `docs/guide/guide.js`: set accurate status badge:
     - `0` (`Hiện có | Available`): already on `main`.
     - `1` (`Xem trước | Preview`): implemented on a feature branch not yet merged into `main`.
     - `2` (`Dự kiến | Planned`): proposed / not yet implemented.
2. **Lifecycle & state hygiene**:
   - Never add an unconditional `setInterval` at top-level; only run timers while an active timed session exists and clear on completion/`pagehide`.
   - Persist progress with stable string IDs from `lessonIds`, never array indices.

### 2. Mandatory Double-Check When Merging Into `main`

Whenever **any** branch is merged into `main` (whether a feature branch or a guide branch), **always double-check `docs/guide/` before finalizing the merge**:

1. **Promote status badges** in `docs/guide/guide.js`:
   - Any feature that is now on `main` must be changed from `Preview` (`1`) to `Available` (`0`), and any `(Xem trước) / (Preview)` suffix removed from `groups` (`guide.js`) and `goals` (`beginner.js`).
2. **Verify parity with `main` UI**:
   - Check `SettingsWindow.xaml` / `SettingsPageId.cs` / `FloatingWindow.xaml` against `docs/guide/simulator.js` and `docs/guide/lessons.js` so no page, mode, or Roadmap stage is missing or mislabeled.
3. **Update the reference commit** in `docs/guide/guide.js` (`#source`).
4. **Run verification**:
   - Verify all lessons render cleanly in both `vi` and `en`, plus `#start` and `#api-keys-*`, with zero JS errors and `swtInterval === null` on idle load.
   - Run `dotnet test PteFloatingSentence.sln` to confirm all Core and Windows tests pass.
