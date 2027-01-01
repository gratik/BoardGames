# Hosting

The game runs on **Azure Container Apps** (Consumption plan, free monthly grant), from a container image on **GitHub's registry** (`ghcr.io/gratik/boardgames`, public like the repo). Every green push to `main` deploys it.

## How it fits together

| Piece | What it is | Why |
|-------|-----------|-----|
| Image | Built by the .NET SDK (`dotnet publish -t:PublishContainer`), no Dockerfile. Base `mcr.microsoft.com/dotnet/aspnet:11.0`, port 8080, non-root | Nothing extra to maintain; no Docker needed locally |
| Registry | GitHub Container Registry, pushed by CI with its own `GITHUB_TOKEN` | Free; Azure Container Registry has no free tier |
| Host | One Container App, `boardgames`, in resource group `boardgames-rg`, UK South | WebSockets (Blazor Server needs them), HTTPS and a `*.azurecontainerapps.io` address included |
| Scale | 0 to 1 replica | Scale to zero keeps it inside the free grant; never more than one because online rooms and circuits live in one server's memory |
| Room store | An Azure Files share mounted at `/mnt/rooms`, named by the `OnlineRooms__Folder` setting | Online games survive a restart, a deploy or scaling to zero (see below); without it they live in memory only |
| Logs | None (environment created with `--logs-destination none`) | Log Analytics is the part that would cost money; `az containerapp logs show` still streams live console logs |
| Deploy | `deploy` job in `.github/workflows/ci.yml`: push image, `az containerapp update`, then wait for a 200 | Signs in to Azure with OpenID Connect: no password stored in GitHub |

### What to expect

- **Cold start:** after a while with no players it scales to zero; the next visit waits several seconds for a replica to start. Returning visitors see a *Waking up the game server* page meanwhile (the service worker in `wwwroot/sw.js` shows `wwwroot/waking.html` when a page load takes over 3.5 s; it polls `/ping` and reloads). A first-ever visit has no worker yet, so it waits on the browser's own spinner.
- **Restarts:** each player's own games, stats and settings are in their browser, so they come back. Online rooms come back too once the room store is set up: each room is a small JSON file, saved after every move, and when the server starts again both seats are held for a day. A page that lost its server reloads itself and goes straight back into its seat. Without the store, a restart (a deploy, or scaling to zero) ends every online game.
- **Forwarded headers:** the ingress terminates HTTPS and forwards plain HTTP; `ASPNETCORE_FORWARDEDHEADERS_ENABLED=true` tells the app the original request was HTTPS.
- **Free grant:** Azure's Consumption plan includes a monthly allowance of vCPU-seconds, GiB-seconds and requests per subscription; a hobby site that scales to zero should stay inside it. Check *Cost Management* in the portal if traffic grows. The app uses 0.5 vCPU and 1 GiB while running.

## One-time setup

Run once, signed in with `az login`. In Git Bash on Windows, `export MSYS_NO_PATHCONV=1` first, or it rewrites `/subscriptions/...` scopes as Windows paths. Names are the ones CI expects (set as repository variables).

```bash
az provider register --namespace Microsoft.App --wait
az group create --name boardgames-rg --location uksouth
az containerapp env create --name boardgames-env --resource-group boardgames-rg --location uksouth --logs-destination none
az containerapp create --name boardgames --resource-group boardgames-rg --environment boardgames-env \
  --image mcr.microsoft.com/k8se/quickstart:latest --target-port 8080 --ingress external --transport auto \
  --min-replicas 0 --max-replicas 1 --cpu 0.5 --memory 1.0Gi \
  --env-vars ASPNETCORE_FORWARDEDHEADERS_ENABLED=true
```

The app starts on Microsoft's placeholder image (which won't answer on 8080, so it shows as unhealthy) until CI's first deploy swaps in the real one.

Then an identity CI can deploy with, trusted only for this repo's `production` environment:

```bash
app=$(az ad app create --display-name boardgames-deploy --query appId -o tsv)
az ad sp create --id "$app"
az ad app federated-credential create --id "$app" --parameters '{"name":"github-production","issuer":"https://token.actions.githubusercontent.com","subject":"repo:gratik@7602369/BoardGames@1307386068:environment:production","audiences":["api://AzureADTokenExchange"]}'
az role assignment create --assignee "$app" --role Contributor --scope "$(az group show -n boardgames-rg --query id -o tsv)"
gh variable set AZURE_CLIENT_ID --body "$app"
gh variable set AZURE_TENANT_ID --body "$(az account show --query tenantId -o tsv)"
gh variable set AZURE_SUBSCRIPTION_ID --body "$(az account show --query id -o tsv)"
gh variable set AZURE_RESOURCE_GROUP --body boardgames-rg
gh variable set AZURE_CONTAINERAPP --body boardgames
```

GitHub's tokens name the owner and repository with their numeric IDs (`owner@id/repo@id`), so the subject must too; a failed `azure/login` prints the exact subject it presented (`AADSTS700213`).

The role is Contributor on the resource group only, so CI can't touch anything else in the subscription. The deploy job is skipped until `AZURE_CLIENT_ID` is set.

The first image push creates the `boardgames` package on GitHub. It came out public (it's linked to the public repo); if it ever doesn't, make it public (package settings → *Change visibility*) so Azure can pull it without credentials.

## The room store (online games that survive a restart)

Rooms are saved to the folder that `OnlineRooms__Folder` names; unset, they aren't saved. A local `dotnet run` uses `App_Data/rooms` in the app's folder (set in `launchSettings.json`, git-ignored). On Azure the folder must be a mounted file share, because a replica's own disk goes when it stops. A share holding a few KB costs very little, but it is not part of the free grant: check the Azure pricing page for Azure Files (Standard, locally redundant). One-time setup, after the steps above (the storage account name must be unique across Azure):

```bash
store=boardgamesrooms$RANDOM
az storage account create -n $store -g boardgames-rg -l uksouth --sku Standard_LRS --kind StorageV2 --min-tls-version TLS1_2 --allow-blob-public-access false
az storage share-rm create --storage-account $store -g boardgames-rg -n rooms --quota 1
az containerapp env storage set -n boardgames-env -g boardgames-rg --storage-name rooms --access-mode ReadWrite \
  --azure-file-account-name $store --azure-file-share-name rooms \
  --azure-file-account-key "$(az storage account keys list -n $store -g boardgames-rg --query [0].value -o tsv)"
az containerapp show -n boardgames -g boardgames-rg -o yaml > app.yaml
```

In `app.yaml`, under `properties.template`, add the volume and mount it in the container, then apply it:

```yaml
    volumes:
    - name: rooms
      storageName: rooms
      storageType: AzureFile
    containers:
    - name: boardgames
      volumeMounts:
      - volumeName: rooms
        mountPath: /mnt/rooms
```

```bash
az containerapp update -n boardgames -g boardgames-rg --yaml app.yaml
az containerapp update -n boardgames -g boardgames-rg --set-env-vars OnlineRooms__Folder=/mnt/rooms
rm app.yaml   # it holds the app's settings; don't commit it
```

CI's deploy only swaps the image, so the volume and setting stay. To check it works: start an online game, make a move, then `az containerapp revision restart` and reload the page.

## Online play: security and fair play

What the server does so that a room can't be taken over, flooded or played unfairly:

- **The server is the referee.** Browsers send only which square was clicked; the server works out the move from its own list of legal moves and plays it only on that seat's turn. Dice are thrown on the server, and their values aren't sent to a page before the roll.
- **No computer help online.** No hints, no AI move scores, no Tic-Tac-Toe fork and block highlights, and the commentator doesn't look ahead ("can X see the win?"). Undo is off, and a new game needs both players to agree.
- **Seats.** A player is the random id their browser tab keeps. The store keeps only its SHA-256, never the id itself or any connection id, so a copy of the store can't be used to take a seat. A seat held for someone who dropped out (or for both players after a restart) can only be taken back by that same tab; anyone else with the code just watches.
- **Codes.** Room codes are 5 characters from 32 (about 33 million). After 5 wrong codes, a page must wait 30 seconds between tries.
- **Quick match.** Strangers are only ever put in rooms opened by a quick match, never in one made with Create room. They see each other as "Player 1" and "Player 2", and can send only the fixed emoji and phrases.
- **Limits.** At most 500 rooms open on the server and 3 hosted by one player. Reactions are limited to one every 0.7 seconds. Saved rooms idle for 7 days aren't brought back.
- **The store.** File names come only from room codes, which must be 5 letters or digits, so nothing a player types can reach another path. Writes go to a temporary file and are then moved into place. On start-up a file that is damaged, too big (over 256 KB), misnamed, or whose moves are no longer legal is skipped and deleted: every saved move goes through the same legality check as live play. If the store can't be read or written, play goes on and the error is logged.

Not covered: anyone can open a second tab and play both sides of their own room. There are no accounts or ratings, so nothing is gained by it.

## Day to day

- **Deploy:** push to `main`. The run summary shows the image and the address.
- **Live logs:** `az containerapp logs show -n boardgames -g boardgames-rg --follow`
- **Roll back:** `az containerapp update -n boardgames -g boardgames-rg --image ghcr.io/gratik/boardgames:<older commit sha>`
- **Try the image locally without Docker:** `dotnet publish src/BoardGames.App -c Release -t:PublishContainer -p:ContainerArchiveOutputPath=boardgames.tar.gz` builds it to a file.
- **Take it down:** `az group delete -n boardgames-rg` removes everything in Azure; also delete the `boardgames-deploy` app registration.

## Release Tagging & Rollback Runbook (`B-520`)

1. **Tag a milestone release:** `git tag -a vYYYY.MM.DD -m "Milestone summary" && git push origin vYYYY.MM.DD`
2. **Verify live revision before cutover:** `curl -fsS https://<app-fqdn>/health` and confirm `status == "ok"` and expected `totalGames`.
3. **Emergency rollback:**
   - List recent GHCR tags or known-good commit SHAs via `git log -n 10 --oneline`.
   - Pin Container App immediately: `az containerapp update -n boardgames -g boardgames-rg --image ghcr.io/gratik/boardgames:<good-sha>`.
   - Re-check `/health` and stream logs with `az containerapp logs show -n boardgames -g boardgames-rg --tail 100`.
   - Open a follow-up revert PR on `main` so the next push stays consistent with production.
