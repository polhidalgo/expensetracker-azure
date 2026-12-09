#!/usr/bin/env bash
# Lets a person sign in to the web app (Microsoft Entra ID, App Service Authentication).
#
#   APP_NAME=expensetracker-pol ./infra/add-user.sh someone@example.com   # invite by email (guest) and allow
#   APP_NAME=expensetracker-pol ./infra/add-user.sh --me                  # allow yourself (setup-auth.sh does this)
#
# A new email gets a Microsoft invitation; they accept it once and then sign in with that email
# (Microsoft account, or a one-time code sent by email). Free: guests are monthly active users,
# and the first 50,000 per month cost nothing.
# Remove access: Entra ID > Enterprise applications > "ExpenseTracker (<app>)" > Users and groups.
#
# Requirements: az (`az login` as the directory admin, i.e. the account that owns the subscription).
set -euo pipefail

APP_NAME="${APP_NAME:?Set APP_NAME, e.g. APP_NAME=expensetracker-pol}"
TARGET="${1:?Usage: APP_NAME=... ./infra/add-user.sh <email>|--me}"
DISPLAY_NAME="ExpenseTracker (${APP_NAME})"
GRAPH="https://graph.microsoft.com/v1.0"

APP_ID=$(az ad app list --display-name "$DISPLAY_NAME" --query "[0].appId" --output tsv)
[[ -n "$APP_ID" ]] || { echo "App registration '$DISPLAY_NAME' not found: run infra/setup-auth.sh first" >&2; exit 1; }
SP_ID=$(az ad sp list --filter "appId eq '$APP_ID'" --query "[0].id" --output tsv)

if [[ "$TARGET" == "--me" ]]; then
  USER_ID=$(az ad signed-in-user show --query id --output tsv)
  LABEL="you"
else
  LABEL="$TARGET"
  # Already in the directory (e.g. invited before)?
  USER_ID=$(az rest --method get --url "$GRAPH/users" \
    --url-parameters "\$filter=mail eq '$TARGET' or userPrincipalName eq '$TARGET'" "\$select=id" \
    --query "value[0].id" --output tsv)
  if [[ -z "$USER_ID" ]]; then
    echo "Inviting $TARGET as a guest (they will get an email from Microsoft)..."
    USER_ID=$(az rest --method post --url "$GRAPH/invitations" \
      --body "{\"invitedUserEmailAddress\": \"$TARGET\", \"inviteRedirectUrl\": \"https://${APP_NAME}.azurewebsites.net\", \"sendInvitationMessage\": true}" \
      --query invitedUser.id --output tsv)
  fi
fi

# Assign the user to the app ("Default Access" role) unless already assigned
ASSIGNED=$(az rest --method get --url "$GRAPH/servicePrincipals/$SP_ID/appRoleAssignedTo" \
  --query "length(value[?principalId=='$USER_ID'])" --output tsv)
if [[ "$ASSIGNED" == "0" ]]; then
  az rest --method post --url "$GRAPH/servicePrincipals/$SP_ID/appRoleAssignedTo" \
    --body "{\"principalId\": \"$USER_ID\", \"resourceId\": \"$SP_ID\", \"appRoleId\": \"00000000-0000-0000-0000-000000000000\"}" \
    --output none
fi
echo "Done: $LABEL can sign in at https://${APP_NAME}.azurewebsites.net"
