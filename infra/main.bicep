// Infrastructure for ExpenseTracker: Linux App Service running .NET 10.
// Deployed by .github/workflows/deploy.yml on every push to main (idempotent: unchanged resources stay as they are).

@description('Web App name. It is also the URL: https://<appName>.azurewebsites.net (must be globally unique).')
@minLength(2)
@maxLength(60)
param appName string

@description('Azure region. Australia East (Sydney) sits next to Neon ap-southeast-2.')
param location string = resourceGroup().location

@secure()
@description('Neon connection string in .NET format: Host=...;Database=neondb;Username=...;Password=...;SSL Mode=Require')
param databaseConnectionString string

@secure()
@description('Groq API key (receipt reading and categorisation)')
param groqApiKey string

@secure()
@description('Bearer token sent by the iPhone shortcuts to /api/wallet')
param walletToken string

@description('Client ID of the Entra ID app registration used for sign-in (infra/setup-auth.sh). Empty = no sign-in.')
param authClientId string = ''

@secure()
@description('Client secret of that app registration')
param authClientSecret string = ''

var authEnabled = !empty(authClientId)
var authSecretSettingName = 'MICROSOFT_PROVIDER_AUTHENTICATION_SECRET'

resource plan 'Microsoft.Web/serverfarms@2024-11-01' = {
  name: 'plan-${appName}'
  location: location
  kind: 'linux'
  sku: {
    name: 'F1' // Free tier: 60 CPU minutes/day, 1 GB RAM. Never change this if it must stay free.
    tier: 'Free'
  }
  properties: {
    reserved: true // Linux
  }
}

resource app 'Microsoft.Web/sites@2024-11-01' = {
  name: appName
  location: location
  kind: 'app,linux'
  properties: {
    serverFarmId: plan.id
    httpsOnly: true
    siteConfig: {
      linuxFxVersion: 'DOTNETCORE|10.0'
      appCommandLine: 'dotnet ExpenseTracker.Api.dll'
      alwaysOn: false // not available on F1
      ftpsState: 'Disabled'
      minTlsVersion: '1.2'
      // Every app setting lives here: a deploy replaces the whole list, so settings added in the portal are lost
      appSettings: concat(
        [
          {
            name: 'GROQ_API_KEY'
            value: groqApiKey
          }
          {
            name: 'WALLET_TOKEN'
            value: walletToken
          }
        ],
        authEnabled
          ? [
              {
                name: authSecretSettingName
                value: authClientSecret
              }
            ]
          : []
      )
      connectionStrings: [
        {
          name: 'Default' // read by the app as ConnectionStrings:Default
          connectionString: databaseConnectionString
          type: 'Custom'
        }
      ]
    }
  }
}

// Sign-in with Microsoft Entra ID (App Service Authentication, "Easy Auth"), checked before requests reach the app.
// Who may sign in is controlled in Entra ID: single-tenant app registration + user assignment required
// (infra/setup-auth.sh, infra/add-user.sh).
resource auth 'Microsoft.Web/sites/config@2024-11-01' = if (authEnabled) {
  parent: app
  name: 'authsettingsV2'
  properties: {
    platform: {
      enabled: true
    }
    globalValidation: {
      requireAuthentication: true
      unauthenticatedClientAction: 'RedirectToLoginPage'
      redirectToProvider: 'azureactivedirectory'
      // The iPhone shortcuts can't sign in interactively: /api/wallet keeps its own Bearer token,
      // and /api/health stays open for the deploy smoke test.
      excludedPaths: [
        '/api/wallet'
        '/api/health'
      ]
    }
    httpSettings: {
      requireHttps: true
    }
    identityProviders: {
      azureActiveDirectory: {
        enabled: true
        registration: {
          clientId: authClientId
          clientSecretSettingName: authSecretSettingName
          openIdIssuer: '${environment().authentication.loginEndpoint}${tenant().tenantId}/v2.0'
        }
      }
    }
    login: {
      tokenStore: {
        enabled: true
      }
      cookieExpiration: {
        convention: 'FixedTime'
        timeToExpiration: '7.00:00:00' // stay signed in for a week
      }
    }
  }
}

// GitHub Actions deploys with Microsoft Entra ID (OIDC), so publish-profile/FTP passwords stay off.
resource scmBasicAuth 'Microsoft.Web/sites/basicPublishingCredentialsPolicies@2024-11-01' = {
  parent: app
  name: 'scm'
  properties: {
    allow: false
  }
}

resource ftpBasicAuth 'Microsoft.Web/sites/basicPublishingCredentialsPolicies@2024-11-01' = {
  parent: app
  name: 'ftp'
  properties: {
    allow: false
  }
}

output defaultHostName string = app.properties.defaultHostName
