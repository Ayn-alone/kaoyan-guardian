# Design Notes

## Privacy model

Raw activity events are stored locally in SQLite. AI requests are generated from daily aggregates: focus minutes, task counts, top domains, and blocked process counts. The assistant service sets `store` to `false` in the Responses API request payload.

## Blocking model

The MVP uses two layers:

1. Browser extension blocking for Chrome and Edge. This is the normal path and does not need administrator rights.
2. Hosts-file fallback for domain blocking. This needs administrator rights and is marker-based so the app can remove only its own managed section.

Game blocking is process-name based. During an active focus session, matching processes are killed and logged.

## Known limitations

- Browser URL tracking depends on the extension being installed and enabled.
- hosts-file blocking is domain-based and does not understand URLs or app-level traffic.
- Process-name blocking is a practical MVP; stronger launch prevention would require a Windows service or policy-level integration.
- This project requires the .NET SDK to build. A runtime alone is not enough.

