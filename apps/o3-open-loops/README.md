# Open loops: the OpenMRS 3 frontend module

Two things inside OpenMRS 3, so a clinician never leaves the chart:

- **Open loops panel** in the patient chart summary (`patient-chart-summary-dashboard-slot`): every open loop for the patient with its urgency, the rule and value that opened it, the owner, the first-contact deadline and the close-by date, and a close form that needs a reason and, for Seen or Transferred, an evidence reference. Every write is confirmed by a person.
- **Worklist** page at `/openmrs/spa/open-loops` (and a link on the home dashboard): a dashboard: figures, breakdowns by type, owner, stage and day opened, then one row per loop, emergencies first, then by the earliest deadline, with a clock bar and the last step, and the clinician rules beside it. It shows patient references only; the chart shows the name.

The module reads `GET /loops/v1/patients/{uuid}/loops` and `GET /loops/v1/worklist` and posts `POST /loops/v1/loops/{id}/close` on the CareLoop gateway (`careloopBaseUrl` in the module config). It writes nothing to OpenMRS.

## Layout

| File | What it is |
| --- | --- |
| `src/routes.json` | Where the page and the two extensions mount, as the O3 app shell reads it |
| `src/index.ts` | `startupApp`, the config schema, the lazy lifecycles |
| `src/loops.ts`, `src/api.ts` | The loop shape, sorting, wording, the close rule, the URLs. Pure, no React |
| `src/open-loops-panel.component.tsx`, `src/worklist.component.tsx` | The React views, styled with the shared design tokens in `apps/design-tokens` |
| `src/loops.test.ts` | `node --test`: order, deadline words, descriptions, `EC_LOOP_03` (no close without evidence), URL encoding |
| `src/types/openmrs-esm-framework.d.ts` | Minimal typings so `tsc` runs without the framework installed; replaced by the real package on `npm install` |

## Run

```bash
make test-o3                      # the logic tests, Node 24 only
cd apps/o3-open-loops && npx tsc --noEmit
npm install && npm run start      # the O3 dev server against a running OpenMRS, needs the openmrs tooling (not run on the build laptop)
npm run build                     # dist/ for the app shell's import map
```

Status on 18 December 2026: built with `npm run build` (webpack on the OpenMRS config, pinned to webpack 5.105.3) in CI and locally; registered in the local O3 shell by `openmrs/frontend/register-module.py` and the Compose mounts on `openmrs-frontend`; the panel, the worklist page and the home link all run against the live gateway. `dist/` is git-ignored, so run `npm run build` once before `make up` to see the module in the shell.
