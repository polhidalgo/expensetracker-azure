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
          {
            // Behind App Service's proxy: lets the app see the original https URL (sign-in redirect URI, secure cookies)
            name: 'ASPNETCORE_FORWARDEDHEADERS_ENABLED'
            value: 'true'
          }
        ],
        // Sign-in with Microsoft Entra ID, done by the app itself (src/ExpenseTracker.Api/Auth/SignIn.cs)
        authEnabled
          ? [
              {
                name: 'Auth__ClientId'
                value: authClientId
              }
              {
                name: 'Auth__TenantId'
                value: tenant().tenantId
              }
              {
                name: 'Auth__ClientSecret'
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

// App Service Authentication ("Easy Auth") stays off: the app signs users in itself with a persistent 30-day
// cookie, because Easy Auth's cookie is session-only and iOS drops it every time it closes the Home Screen app.
// Who may sign in is still controlled in Entra ID: single-tenant app registration + user assignment required
// (infra/setup-auth.sh, infra/add-user.sh).
resource easyAuthOff 'Microsoft.Web/sites/config@2024-11-01' = {
  parent: app
  name: 'authsettingsV2'
  properties: {
    platform: {
      enabled: false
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
