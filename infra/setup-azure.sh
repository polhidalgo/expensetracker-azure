#!/usr/bin/env bash
# One-time setup so GitHub Actions can create the infrastructure and deploy the app.
#
# Creates the resource group, a managed identity that GitHub Actions logs in as (OIDC, no passwords),
# gives it Contributor on that resource group only, and stores the IDs and app secrets in GitHub.
#
# Requirements: az (run `az login` first) and gh (logged in as the repo owner).
# Usage:        APP_NAME=expensetracker-pol ./infra/setup-azure.sh
set -euo pipefail

APP_NAME="${APP_NAME:?Set APP_NAME, e.g. APP_NAME=expensetracker-pol ./infra/setup-azure.sh}"
REPO="${REPO:-polhidalgo/expensetracker-azure}"
RESOURCE_GROUP="${RESOURCE_GROUP:-rg-expensetracker}"
LOCATION="${LOCATION:-australiaeast}"
IDENTITY="id-${APP_NAME}-github"

echo "Azure subscription: $(az account show --query name --output tsv)"
echo "GitHub account:     $(gh api user --jq .login)"
read -r -p "Continue? [y/N] " answer
[[ "$answer" =~ ^[Yy]$ ]] || exit 1

SUBSCRIPTION_ID=$(az account show --query id --output tsv)
TENANT_ID=$(az account show --query tenantId --output tsv)

echo "Registering resource providers (first time can take a minute)..."
az provider register --namespace Microsoft.Web --wait
az provider register --namespace Microsoft.ManagedIdentity --wait

echo "Creating resource group $RESOURCE_GROUP in $LOCATION..."
az group create --name "$RESOURCE_GROUP" --location "$LOCATION" --output none

echo "Creating identity $IDENTITY..."
az identity create --resource-group "$RESOURCE_GROUP" --name "$IDENTITY" --output none
CLIENT_ID=$(az identity show --resource-group "$RESOURCE_GROUP" --name "$IDENTITY" --query clientId --output tsv)
PRINCIPAL_ID=$(az identity show --resource-group "$RESOURCE_GROUP" --name "$IDENTITY" --query principalId --output tsv)

# Repos created after July 2026 use GitHub's immutable OIDC subject (owner/repo names + numeric IDs)
SUBJECT=$(gh api "repos/$REPO" --jq '"repo:\(.owner.login)@\(.owner.id)/\(.name)@\(.id):ref:refs/heads/main"')
echo "Trusting GitHub Actions runs with subject $SUBJECT..."
action=create
if az identity federated-credential show --resource-group "$RESOURCE_GROUP" --identity-name "$IDENTITY" \
    --name github-main --output none 2>/dev/null; then
  action=update
fi
az identity federated-credential "$action" --resource-group "$RESOURCE_GROUP" --identity-name "$IDENTITY" \
  --name github-main \
  --issuer "https://token.actions.githubusercontent.com" \
  --subject "$SUBJECT" \
  --audiences "api://AzureADTokenExchange" \
  --output none

echo "Granting Contributor on $RESOURCE_GROUP only..."
az role assignment create \
  --assignee-object-id "$PRINCIPAL_ID" --assignee-principal-type ServicePrincipal \
  --role Contributor \
  --scope "$(az group show --name "$RESOURCE_GROUP" --query id --output tsv)" \
  --output none

echo "Saving Azure IDs and settings in GitHub..."
gh secret set AZURE_CLIENT_ID --repo "$REPO" --body "$CLIENT_ID"
gh secret set AZURE_TENANT_ID --repo "$REPO" --body "$TENANT_ID"
gh secret set AZURE_SUBSCRIPTION_ID --repo "$REPO" --body "$SUBSCRIPTION_ID"
gh variable set AZURE_RESOURCE_GROUP --repo "$REPO" --body "$RESOURCE_GROUP"
gh variable set AZURE_WEBAPP_NAME --repo "$REPO" --body "$APP_NAME"

echo
echo "Now paste each app secret when asked (input is hidden):"
echo "  DATABASE_CONNECTION_STRING  Neon production, .NET format (Host=...;Database=neondb;...)"
echo "  GROQ_API_KEY                same as in Vercel"
echo "  WALLET_TOKEN                same as in the iPhone shortcuts"
for name in DATABASE_CONNECTION_STRING GROQ_API_KEY WALLET_TOKEN; do
  gh secret set "$name" --repo "$REPO"
done

echo
echo "Done. Wait 1-2 minutes for the role assignment to propagate, then run the workflow."
echo "The app will be at https://${APP_NAME}.azurewebsites.net"