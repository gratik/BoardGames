# BoardGames

A large board and table game collection built with **.NET 11** and **Blazor Server**.

## Run locally

```bash
dotnet run --project src/BoardGames.App
```

Then open the URL printed in the terminal.

## Repository guide

- Docs index: [docs/README.md](./docs/README.md)
- Changelog entries shown in-app: [changelog/](./changelog/)
- Main app project: [src/BoardGames.App/](./src/BoardGames.App/)

## Catalog size

The app currently ships about **176 catalog games** (plus handheld/tabletop/vector console games listed separately in the app).

## Online hosting note

Current online-room state is in-process/in-file-store, so production hosting is effectively **single replica** today.
Scale-out past one replica needs shared real-time/session infrastructure (for example Azure SignalR plus a shared room store, or sticky-session routing with shared state).
The wake-up path remains `waking.html` + `/ping`.
Online room identity is tab-local (`sessionStorage`) rather than account-based auth; room PINs protect joining by code but are not a replacement for full user identity.

## Live URL

No public production URL is declared in this repository.

## License

Licensed under the [MIT License](./LICENSE).
