# Hosting

The game runs on **Azure Container Apps** (Consumption plan, free monthly grant), from a container image on **GitHub's registry** (`ghcr.io/gratik/boardgames`, public like the repo). Every green push to `main` deploys it.

## How it fits together

| Piece | What it is | Why |
|-------|-----------|-----|
| Image | Built by the .NET SDK (`dotnet publish -t:PublishContainer`), no Dockerfile. Base `mcr.microsoft.com/dotnet/aspnet:11.0`, port 8080, non-root | Nothing extra to maintain; no Docker needed locally |
| Registry | GitHub Container Registry, pushed by CI with its own `GITHUB_TOKEN` | Free; Azure Container Registry has no free tier |
| Host | One Container App, `boardgames`, in resource group `boardgames-rg`, UK South | WebSockets (Blazor Server needs them), HTTPS and a `*.azurecontainerapps.io` address included |
| Scale | 0 to 1 replica | Scale to zero keeps it inside the free grant; never more than one because online rooms and circuits live in one server's memory |
| Logs | None (environment created with `--logs-destination none`) | Log Analytics is the part that would cost money; `az containerapp logs show` still streams live console logs |
| Deploy | `deploy` job in `.github/workflows/ci.yml`: push image, `az containerapp update`, then wait for a 200 | Signs in to Azure with OpenID Connect: no password stored in GitHub |

### What to expect

- **Cold start:** after a while with no players it scales to zero; the next visit waits several seconds for a replica to start.
- **Restarts drop online rooms and open games' server state.** Each player's own games, stats and settings are in their browser, so they come back; an online game in progress does not. A deploy restarts it too.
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

## Day to day

- **Deploy:** push to `main`. The run summary shows the image and the address.
- **Live logs:** `az containerapp logs show -n boardgames -g boardgames-rg --follow`
- **Roll back:** `az containerapp update -n boardgames -g boardgames-rg --image ghcr.io/gratik/boardgames:<older commit sha>`
- **Try the image locally without Docker:** `dotnet publish src/BoardGames.App -c Release -t:PublishContainer -p:ContainerArchiveOutputPath=boardgames.tar.gz` builds it to a file.
- **Take it down:** `az group delete -n boardgames-rg` removes everything in Azure; also delete the `boardgames-deploy` app registration.
