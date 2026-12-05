#!/usr/bin/env bash
# Idempotently provisions Microsoft Entra External ID (CIAM) app registrations
# for Yuzuy: `yuzuy-api` (exposes `access_as_user`, v2 tokens with `email`)
# and `yuzuy-android` (public client, redirect URI `dev.chelomama.yuzuy://auth`).
#
# Usage:
#   ./infra/scripts/bootstrap-entra-apps.sh --tenant <CIAM_TENANT_ID> [--subdomain yuzuy]
#
# Prerequisites:
#   - Azure CLI (`az`) logged into the target Entra External ID tenant:
#       az login --tenant <CIAM_TENANT_ID> --allow-no-subscriptions
#   - `jq` installed

set -euo pipefail

TENANT_ID=""
SUBDOMAIN="yuzuy"
API_APP_NAME="yuzuy-api"
MOBILE_APP_NAME="yuzuy-android"
MOBILE_REDIRECT_URI="dev.chelomama.yuzuy://auth"
WEB_APP_NAME="yuzuy-web"
WEB_REDIRECT_URI_PROD="https://app.getyuzuy.com/auth/callback"
WEB_REDIRECT_URI_LOCAL="http://localhost:5173/auth/callback"
API_SCOPE_NAME="access_as_user"
# Deterministic UUID for the `access_as_user` OAuth2 delegated permission scope.
DEFAULT_SCOPE_ID="7b1d8b5a-3e6d-4b7e-9c2a-8f4e2d1a0b3c"

# Microsoft Graph well-known resource & delegated permission IDs
MS_GRAPH_APP_ID="00000003-0000-0000-c000-000000000000"
SCOPE_OPENID="37f7f235-527c-4136-accd-4a02d197296e"
SCOPE_PROFILE="14dad69e-099b-42c9-810b-d002981feec1"
SCOPE_EMAIL="64a6cdd6-aab1-4aaf-94b8-3cc8405e90d0"
SCOPE_OFFLINE_ACCESS="7427e0e9-2fba-42fe-b0c0-848c9e6a8182"

usage() {
  cat <<EOF
Usage: $0 --tenant <CIAM_TENANT_ID> [--subdomain <SUBDOMAIN>]

Options:
  --tenant <GUID>       Microsoft Entra External ID (CIAM) tenant ID (required)
  --subdomain <NAME>    CIAM tenant subdomain, e.g. 'yuzuy' (default: yuzuy)
  -h, --help            Show this help
EOF
}

while [[ $# -gt 0 ]]; do
  case "$1" in
    --tenant)
      TENANT_ID="${2:-}"
      shift 2
      ;;
    --subdomain)
      SUBDOMAIN="${2:-}"
      shift 2
      ;;
    -h|--help)
      usage
      exit 0
      ;;
    *)
      echo "Unknown argument: $1" >&2
      usage >&2
      exit 1
      ;;
  esac
done

if [[ -z "$TENANT_ID" ]]; then
  echo "Error: --tenant <CIAM_TENANT_ID> is required." >&2
  usage >&2
  exit 1
fi

for cmd in az jq; do
  if ! command -v "$cmd" >/dev/null 2>&1; then
    echo "Error: required command '$cmd' is not installed." >&2
    exit 1
  fi
done

ACTIVE_TENANT="$(az account show --query tenantId -o tsv 2>/dev/null || true)"
if [[ "$ACTIVE_TENANT" != "$TENANT_ID" ]]; then
  echo "Error: Azure CLI is currently logged into tenant '${ACTIVE_TENANT:-none}', expected '$TENANT_ID'." >&2
  echo "Run: az login --tenant $TENANT_ID --allow-no-subscriptions" >&2
  exit 1
fi

echo "==> Provisioning '$API_APP_NAME' in Entra External ID tenant $TENANT_ID..."

API_OBJECT_ID="$(az ad app list --display-name "$API_APP_NAME" --query "[?displayName=='$API_APP_NAME'].id | [0]" -o tsv)"
if [[ -z "$API_OBJECT_ID" ]]; then
  API_OBJECT_ID="$(az ad app create \
    --display-name "$API_APP_NAME" \
    --sign-in-audience AzureADMyOrg \
    --query id -o tsv)"
  echo "    Created app registration '$API_APP_NAME' (objectId: $API_OBJECT_ID)"
else
  echo "    Found existing app registration '$API_APP_NAME' (objectId: $API_OBJECT_ID)"
fi

API_APP_ID="$(az ad app show --id "$API_OBJECT_ID" --query appId -o tsv)"

# Preserve existing scope ID if already configured; otherwise use deterministic default.
EXISTING_SCOPE_ID="$(az rest --method GET \
  --url "https://graph.microsoft.com/v1.0/applications/$API_OBJECT_ID?\$select=api" \
  --query "api.oauth2PermissionScopes[?value=='$API_SCOPE_NAME'].id | [0]" -o tsv 2>/dev/null || true)"
SCOPE_ID="${EXISTING_SCOPE_ID:-$DEFAULT_SCOPE_ID}"

API_PATCH_BODY="$(jq -n \
  --arg uri "api://$API_APP_ID" \
  --arg scopeId "$SCOPE_ID" \
  --arg scopeName "$API_SCOPE_NAME" \
  '{
    identifierUris: [$uri],
    api: {
      requestedAccessTokenVersion: 2,
      oauth2PermissionScopes: [
        {
          id: $scopeId,
          adminConsentDescription: "Allow the Yuzuy mobile app to access the Yuzuy API on behalf of the signed-in user.",
          adminConsentDisplayName: "Access Yuzuy API",
          isEnabled: true,
          type: "User",
          userConsentDescription: "Allow Yuzuy to access your account data.",
          userConsentDisplayName: "Access Yuzuy API",
          value: $scopeName
        }
      ]
    },
    optionalClaims: {
      accessToken: [
        { name: "email", essential: false }
      ],
      idToken: [
        { name: "email", essential: false }
      ]
    }
  }')"

az rest --method PATCH \
  --url "https://graph.microsoft.com/v1.0/applications/$API_OBJECT_ID" \
  --headers "Content-Type=application/json" \
  --body "$API_PATCH_BODY" >/dev/null

# Ensure Service Principal exists for yuzuy-api.
if [[ -z "$(az ad sp list --filter "appId eq '$API_APP_ID'" --query "[0].id" -o tsv)" ]]; then
  az ad sp create --id "$API_APP_ID" >/dev/null
  echo "    Created service principal for '$API_APP_NAME'"
fi

echo "==> Provisioning '$MOBILE_APP_NAME' (public client)..."

MOBILE_OBJECT_ID="$(az ad app list --display-name "$MOBILE_APP_NAME" --query "[?displayName=='$MOBILE_APP_NAME'].id | [0]" -o tsv)"
if [[ -z "$MOBILE_OBJECT_ID" ]]; then
  MOBILE_OBJECT_ID="$(az ad app create \
    --display-name "$MOBILE_APP_NAME" \
    --sign-in-audience AzureADMyOrg \
    --query id -o tsv)"
  echo "    Created app registration '$MOBILE_APP_NAME' (objectId: $MOBILE_OBJECT_ID)"
else
  echo "    Found existing app registration '$MOBILE_APP_NAME' (objectId: $MOBILE_OBJECT_ID)"
fi

MOBILE_APP_ID="$(az ad app show --id "$MOBILE_OBJECT_ID" --query appId -o tsv)"

MOBILE_PATCH_BODY="$(jq -n \
  --arg redirectUri "$MOBILE_REDIRECT_URI" \
  --arg apiAppId "$API_APP_ID" \
  --arg apiScopeId "$SCOPE_ID" \
  --arg graphAppId "$MS_GRAPH_APP_ID" \
  --arg openid "$SCOPE_OPENID" \
  --arg profile "$SCOPE_PROFILE" \
  --arg email "$SCOPE_EMAIL" \
  --arg offline "$SCOPE_OFFLINE_ACCESS" \
  '{
    isFallbackPublicClient: true,
    publicClient: {
      redirectUris: [$redirectUri]
    },
    requiredResourceAccess: [
      {
        resourceAppId: $apiAppId,
        resourceAccess: [
          { id: $apiScopeId, type: "Scope" }
        ]
      },
      {
        resourceAppId: $graphAppId,
        resourceAccess: [
          { id: $openid, type: "Scope" },
          { id: $profile, type: "Scope" },
          { id: $email, type: "Scope" },
          { id: $offline, type: "Scope" }
        ]
      }
    ]
  }')"

az rest --method PATCH \
  --url "https://graph.microsoft.com/v1.0/applications/$MOBILE_OBJECT_ID" \
  --headers "Content-Type=application/json" \
  --body "$MOBILE_PATCH_BODY" >/dev/null

if [[ -z "$(az ad sp list --filter "appId eq '$MOBILE_APP_ID'" --query "[0].id" -o tsv)" ]]; then
  az ad sp create --id "$MOBILE_APP_ID" >/dev/null
  echo "    Created service principal for '$MOBILE_APP_NAME'"
fi

echo "==> Provisioning '$WEB_APP_NAME' (SPA public client)..."

WEB_OBJECT_ID="$(az ad app list --display-name "$WEB_APP_NAME" --query "[?displayName=='$WEB_APP_NAME'].id | [0]" -o tsv)"
if [[ -z "$WEB_OBJECT_ID" ]]; then
  WEB_OBJECT_ID="$(az ad app create \
    --display-name "$WEB_APP_NAME" \
    --sign-in-audience AzureADMyOrg \
    --query id -o tsv)"
  echo "    Created app registration '$WEB_APP_NAME' (objectId: $WEB_OBJECT_ID)"
else
  echo "    Found existing app registration '$WEB_APP_NAME' (objectId: $WEB_OBJECT_ID)"
fi

WEB_APP_ID="$(az ad app show --id "$WEB_OBJECT_ID" --query appId -o tsv)"

WEB_PATCH_BODY="$(jq -n \
  --arg prodUri "$WEB_REDIRECT_URI_PROD" \
  --arg localUri "$WEB_REDIRECT_URI_LOCAL" \
  --arg apiAppId "$API_APP_ID" \
  --arg apiScopeId "$SCOPE_ID" \
  --arg graphAppId "$MS_GRAPH_APP_ID" \
  --arg openid "$SCOPE_OPENID" \
  --arg profile "$SCOPE_PROFILE" \
  --arg email "$SCOPE_EMAIL" \
  --arg offline "$SCOPE_OFFLINE_ACCESS" \
  '{
    spa: {
      redirectUris: [$prodUri, $localUri]
    },
    requiredResourceAccess: [
      {
        resourceAppId: $apiAppId,
        resourceAccess: [
          { id: $apiScopeId, type: "Scope" }
        ]
      },
      {
        resourceAppId: $graphAppId,
        resourceAccess: [
          { id: $openid, type: "Scope" },
          { id: $profile, type: "Scope" },
          { id: $email, type: "Scope" },
          { id: $offline, type: "Scope" }
        ]
      }
    ]
  }')"

az rest --method PATCH \
  --url "https://graph.microsoft.com/v1.0/applications/$WEB_OBJECT_ID" \
  --headers "Content-Type=application/json" \
  --body "$WEB_PATCH_BODY" >/dev/null

if [[ -z "$(az ad sp list --filter "appId eq '$WEB_APP_ID'" --query "[0].id" -o tsv)" ]]; then
  az ad sp create --id "$WEB_APP_ID" >/dev/null
  echo "    Created service principal for '$WEB_APP_NAME'"
fi

# Pre-authorize yuzuy-android and yuzuy-web on yuzuy-api so sign-in does not show an extra consent prompt.
PREAUTH_BODY="$(jq -n \
  --arg mobileAppId "$MOBILE_APP_ID" \
  --arg webAppId "$WEB_APP_ID" \
  --arg scopeId "$SCOPE_ID" \
  '{
    api: {
      preAuthorizedApplications: [
        {
          appId: $mobileAppId,
          delegatedPermissionIds: [$scopeId]
        },
        {
          appId: $webAppId,
          delegatedPermissionIds: [$scopeId]
        }
      ]
    }
  }')"

az rest --method PATCH \
  --url "https://graph.microsoft.com/v1.0/applications/$API_OBJECT_ID" \
  --headers "Content-Type=application/json" \
  --body "$PREAUTH_BODY" >/dev/null

echo ""
echo "Done! Next steps:"
echo ""
echo "1. Local API user-secrets (from repo root):"
echo "   dotnet user-secrets --project src/Yuzuy.Api set \"Entra:TenantId\" \"$TENANT_ID\""
echo "   dotnet user-secrets --project src/Yuzuy.Api set \"Entra:ClientId\" \"$API_APP_ID\""
echo ""
echo "2. Flutter local config (save to gitignored mobile/config/azure.json):"
cat <<EOF
{
  "API_BASE_URL": "https://<your-container-app-fqdn>",
  "ENTRA_TENANT_SUBDOMAIN": "$SUBDOMAIN",
  "ENTRA_TENANT_ID": "$TENANT_ID",
  "ENTRA_CLIENT_ID": "$MOBILE_APP_ID",
  "ENTRA_API_SCOPE": "api://$API_APP_ID/$API_SCOPE_NAME"
}
EOF
echo ""
echo "3. Web SPA local config (save to gitignored web/.env.local):"
cat <<EOF
VITE_API_BASE_URL=https://api.getyuzuy.com
VITE_ENTRA_TENANT_SUBDOMAIN=$SUBDOMAIN
VITE_ENTRA_TENANT_ID=$TENANT_ID
VITE_ENTRA_CLIENT_ID=$WEB_APP_ID
VITE_ENTRA_API_SCOPE=api://$API_APP_ID/$API_SCOPE_NAME
EOF
echo ""
echo "4. Bicep deployment parameters:"
echo "   entraTenantId    = '$TENANT_ID'"
echo "   entraApiClientId = '$API_APP_ID'"
