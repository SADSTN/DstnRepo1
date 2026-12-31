# Technical Design Document (TDD)

## Overview

This document captures the current technical implementation details for the recent `MyAspireApp.ApiService` changes affecting package resolution, configuration composition, startup guards, diagnostics, and RBAC.

## Components affected

- `MyAspireApp.ApiService/MyAspireApp.ApiService.csproj`
- `MyAspireApp.ApiService/Program.cs`
- `MyAspireApp.ApiService/Options/UpsOptions.cs`
- `MyAspireApp.AppHost/AppHost.cs`
- `README.md`
- `_bmad-output/epic-ups-shipping-estimates/arch-epic-ups-shipping-estimates/arch-epic-ups-shipping-estimates.md`

## 1. Package and build resolution

### Problem addressed

`NU1605` downgrade conflicts affected `MyAspireApp.ApiService` dependency resolution around Azure App Configuration packages.

### Technical resolution

The project file explicitly pins:

- `Microsoft.Extensions.Configuration.AzureAppConfiguration` `8.6.1`
- `Azure.Data.AppConfiguration` `1.11.0`

### Impact

- Stabilizes restore and build behavior.
- Makes the Azure App Configuration dependency graph explicit instead of relying on transitive selection.

## 2. Configuration architecture

### Secret vs. non-secret split

#### Azure Key Vault

Key Vault stores credentials only.

Documented mapping example:

- `Ups--ClientSecret` → `Ups:ClientSecret`

This uses standard .NET configuration key translation where `--` maps to `:`.

#### Azure App Configuration

App Configuration stores non-secret metadata:

- `Ups:ClientId`
- `Ups:BaseUrl`
- `Ups:TokenUrl` (optional)
- `SharePoint:SiteUrl`

### Strongly typed options

`MyAspireApp.ApiService/Options/UpsOptions.cs` defines:

- `SectionName = "Ups"`
- `ClientId`
- `ClientSecret`
- `BaseUrl`
- `TokenUrl`

`Program.cs` binds the `Ups` section through `AddOptions<UpsOptions>().Bind(...)`.

## 3. Startup flow in `Program.cs`

### Azure credential initialization

Startup constructs a `DefaultAzureCredential` for Azure dependency access.

### App Configuration bootstrap guard

`Program.cs` reads:

- `Endpoints:AppConfiguration`
- `ConnectionStrings:appconfig`

Load behavior:

1. If `Endpoints:AppConfiguration` is a valid absolute URI, connect using endpoint + `DefaultAzureCredential`.
2. Else if `ConnectionStrings:appconfig` is present, connect using the connection string.
3. Else skip App Configuration registration.

### Key Vault bootstrap guard

`builder.Configuration.AddAzureKeyVaultSecrets(connectionName: "keyvault")` is wrapped in a `try/catch (InvalidOperationException)`.

Purpose:

- Prevent local startup failure when Aspire has not injected the `keyvault` connection.

### Shipping options startup validation

`ShippingOptions.ValidateOnStart()` is currently guarded so it does not run in:

- `Development`
- `Local`

This behavior is implemented using the `isLocalLikeEnvironment` check.

### Diagnostic endpoint

`GET /config-check` returns only these booleans:

- `HasSharePointSiteUrl`
- `HasUpsClientId`
- `HasUpsBaseUrl`
- `HasUpsSecret`

Security note:

- No raw configuration values are returned.

## 4. AppHost dependency wiring

`MyAspireApp.AppHost/AppHost.cs` currently provisions and references:

- `keyVault = builder.AddAzureKeyVault("keyvault")`
- `appConfig = builder.AddAzureAppConfiguration("appconfig")`

`apiservice` is configured with:

- `.WithReference(keyVault)`
- `.WithReference(appConfig)`
- `.WaitFor(keyVault)`
- `.WaitFor(appConfig)`

This confirms the current expected bootstrap path for deployed environments.

## 5. Security and RBAC model

### Separation of responsibilities

#### Control plane / administration

Use higher-privilege roles for managing resource contents through Azure administration workflows:

- `Key Vault Secrets Officer`
- `App Configuration Data Owner`

#### Data plane / runtime

Use runtime read roles for managed identities or approved app identities:

- `Key Vault Secrets User`
- `App Configuration Data Reader`

### Security rules

- Do not commit secrets, credentials, or tokens.
- Do not document real secret values.
- Do not expose raw values through diagnostics.
- Keep AppHost responsible for resource references rather than embedding secret values in source.

## 6. Operational verification

### Files updated or expected to reflect these changes

- `C:\Projects\DstnRepo1\DstnRepo1\README.md`
- `C:\Projects\DstnRepo1\DstnRepo1\docs\FDD.md`
- `C:\Projects\DstnRepo1\DstnRepo1\docs\TDD.md`
- `C:\Projects\DstnRepo1\DstnRepo1\_bmad-output\epic-ups-shipping-estimates\arch-epic-ups-shipping-estimates\arch-epic-ups-shipping-estimates.md`

### Pre-deploy checks

1. Run `aspire deploy --environment Development`.
2. Verify AppHost continues to inject both `keyvault` and `appconfig` references.
3. Verify Key Vault contains `Ups--ClientSecret`.
4. Verify App Configuration contains `Ups:ClientId`, `Ups:BaseUrl`, optional `Ups:TokenUrl`, and `SharePoint:SiteUrl`.
5. Verify `/config-check` returns presence booleans only.

## 7. Manual sync considerations

No external FDD/TDD source was found in the repository itself. If the team also maintains design docs outside the repo, such as in Google Drive, Confluence, or another controlled location, those copies require manual synchronization.