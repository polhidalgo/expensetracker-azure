#!/usr/bin/env bash
# One-time setup of sign-in for the web app (Microsoft Entra ID; the app signs users in itself).
#
# Creates a single-tenant app registration (only accounts in your directory can sign in), makes sign-in
# require an explicit assignment, assigns you, and stores in GitHub:
#   AUTH_CLIENT_ID (variable) and AUTH_CLIENT_SECRET (secret, never printed).
# The next deploy turns sign-in on. Everything here is free (Entra ID Free).
#
# Re-running is safe and rotates the client secret (it lasts 2 years: re-run before it expires).
#
# Requirements: az (`az login` as the directory admin) and gh (logged in as the repo owner).
# Usage:        APP_NAME=expensetracker-pol ./infra/setup-auth.sh
set -euo pipefail

APP_NAME="${APP_NAME:?Set APP_NAME, e.g. APP_NAME=expensetracker-pol ./infra/setup-auth.sh}"
REPO="${REPO:-polhidalgo/expensetracker-azure}"
DISPLAY_NAME="ExpenseTracker (${APP_NAME})"
# Kept from App Service Authentication: the app uses the same callback path (Auth/SignIn.cs)
REDIRECT_URI="https://${APP_NAME}.azurewebsites.net/.auth/login/aad/callback"
GRAPH="https://graph.microsoft.com/v1.0"

echo "Directory:      $(az account show --query tenantDefaultDomain --output tsv 2>/dev/null || az account show --query tenantId --output tsv)"
echo "GitHub account: $(gh api user --jq .login)"
read -r -p "Continue? [y/N] " answer
[[ "$answer" =~ ^[Yy]$ ]] || exit 1

echo "App registration '$DISPLAY_NAME'..."
APP_ID=$(az ad app list --display-name "$DISPLAY_NAME" --query "[0].appId" --output tsv)
if [[ -z "$APP_ID" ]]; then
  APP_ID=$(az ad app create --display-name "$DISPLAY_NAME" \
    --sign-in-audience AzureADMyOrg \
    --web-redirect-uris "$REDIRECT_URI" \
    --enable-id-token-issuance true \
    --query appId --output tsv)
fi

echo "Enterprise application (who may sign in)..."
SP_ID=$(az ad sp list --filter "appId eq '$APP_ID'" --query "[0].id" --output tsv)
[[ -n "$SP_ID" ]] || SP_ID=$(az ad sp create --id "$APP_ID" --query id --output tsv)
# Only users explicitly assigned to the app can sign in, even inside your directory
az rest --method patch --url "$GRAPH/servicePrincipals/$SP_ID" \
  --body '{"appRoleAssignmentRequired": true}' --output none

"$(dirname "$0")/add-user.sh" --me

echo "Saving client ID and a new client secret in GitHub..."
gh variable set AUTH_CLIENT_ID --repo "$REPO" --body "$APP_ID"
az ad app credential reset --id "$APP_ID" --display-name "github-actions" --years 2 \
  --query password --output tsv | gh secret set AUTH_CLIENT_SECRET --repo "$REPO"

echo
echo "Done. The next deploy (push to main or Run workflow) turns sign-in on."
echo "To let someone else in: APP_NAME=$APP_NAME ./infra/add-user.sh their@email.com"
