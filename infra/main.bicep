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
      appSettings: [
        {
          name: 'GROQ_API_KEY'
          value: groqApiKey
        }
        {
          name: 'WALLET_TOKEN'
          value: walletToken
        }
      ]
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