---
name: benchmark-game-ai
description: >-
  Use this skill when tuning AI heuristics, look-ahead budgets, or evaluation
  weights for any board or card game (such as Spider, Chess, Go, or trick-taking
  games) in BoardGames OS.
---

# Paired Game AI Benchmarking

Never ship an AI tweak on intuition alone — always verify with paired apples-to-apples trials.

## Protocol

1. **Zero peeking / fair information:** Verify the AI never inspects hidden cards/stock order (e.g., `WithFourSuits_TheComputerDoesNotPeek` in `SpiderTests.cs`).
2. **Establish baseline first:** Measure current `HEAD` in **Release** mode across a fixed seed/deal range split into:
   - **Dev set** (e.g., 160 deals `600..759`)
   - **Held-out validation set** (e.g., 240 deals `760..999`)
   - Keep the **move cap identical** across every run.
3. **Test one hypothesis at a time:** Change one weight or budget, run the dev set, and compare wins + secondary metric (e.g., cleared runs).
4. **Validate winners on the held-out set:** Only keep a change that improves **both** dev and held-out sets (apples-to-apples against the baseline run on the same held-out range).
5. **Reject and revert regressions immediately:** Do not commit tweaks that tie or regress.
6. **Never weaken regression tests:** If a stronger AI shifts lines on a single previously pinned deal, replace/expand with *more* verified winning deals (e.g., 2 → 4 deals) and explain why in the test doc comment.
7. **Archive results:** Record the full paired table (accepted and rejected candidates!) in the GitHub issue comment, `changelog/*.md`, and `docs/backlog-500.md`.
