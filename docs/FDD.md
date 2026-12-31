# Functional Design Document (FDD)

## Purpose

This document describes the current functional behavior of the UPS and SharePoint integration hosted in `MyAspireApp.ApiService`, including the recently implemented dependency, configuration, startup, and security changes.

## Scope

The service processes shipping-related workloads and depends on:

- Azure App Configuration for non-secret application metadata
- Azure Key Vault for credentials and secrets
- Aspire AppHost resource injection for cloud bootstrap
- UPS configuration under the `Ups` section
- SharePoint configuration for site targeting

## Functional behavior

### 1. Configuration source separation

The application now separates secret and non-secret values by responsibility:

- **Azure Key Vault** holds credentials only.
- **Azure App Configuration** holds non-secret metadata required at runtime.

Functional expectations:

- `Ups--ClientSecret` in Key Vault is exposed to the app as `Ups:ClientSecret`.
- `Ups:ClientId`, `Ups:BaseUrl`, optional `Ups:TokenUrl`, and `SharePoint:SiteUrl` are supplied through App Configuration.
- The service must not require secret values to be committed in source-controlled settings files.

### 2. UPS options binding

The service binds the `Ups` configuration section into `MyAspireApp.ApiService/Options/UpsOptions.cs`.

Current option members:

- `ClientId`
- `ClientSecret`
- `BaseUrl`
- `TokenUrl` (optional)

Functional outcome:

- UPS configuration is available through a single strongly typed section name, `Ups`.
- Secret values remain externalized even though they are bound into the same options object at runtime.

### 3. Defensive startup behavior

The application now starts more safely across local and deployed environments.

#### Key Vault guard

`AddAzureKeyVaultSecrets(connectionName: "keyvault")` is wrapped so the application can still start locally when Aspire has not injected the Key Vault connection.

Expected behavior:

- Local developers can start the service without a hard failure caused solely by missing Aspire-provided Key Vault bootstrap values.
- Deployed environments still use the injected Key Vault reference when present.

#### App Configuration guard

Azure App Configuration is loaded only when one of these bootstrap inputs is present:

- `Endpoints:AppConfiguration`
- `ConnectionStrings:appconfig`

Expected behavior:

- The application can start without attempting an invalid App Configuration connection when local bootstrap settings are absent.
- In Azure or configured local environments, App Configuration is loaded through the provided endpoint or connection string.

### 4. Configuration diagnostics endpoint

The service exposes `GET /config-check`.

This endpoint returns boolean presence flags only:

- `HasSharePointSiteUrl`
- `HasUpsClientId`
- `HasUpsBaseUrl`
- `HasUpsSecret`

Expected behavior:

- Operators and developers can confirm whether required configuration is present.
- The endpoint does not reveal any secret values, raw tokens, or actual connection details.

### 5. Build and package resolution

The API project now explicitly pins packages required to prevent the prior `NU1605` package downgrade issue.

Pinned versions:

- `Microsoft.Extensions.Configuration.AzureAppConfiguration` `8.6.1`
- `Azure.Data.AppConfiguration` `1.11.0`

Functional outcome:

- Restore/build should resolve Azure App Configuration dependencies deterministically.
- The service avoids ambiguity introduced by transitive package resolution.

### 6. Access control model

The design distinguishes portal/admin management from runtime access.

#### Control-plane roles

Used for administering resources through Azure management surfaces:

- `Key Vault Secrets Officer`
- `App Configuration Data Owner`

#### Data-plane runtime roles

Used by managed identities or approved runtime identities:

- `Key Vault Secrets User`
- `App Configuration Data Reader`

Functional outcome:

- Administrative authority is separated from application runtime access.
- Runtime identities receive read-only access needed for secret/config consumption rather than elevated management permissions.

## Baseline Azure environment

When the existing provisioned baseline is referenced, use only these names:

- Resource group: `RG_Aspire_Sharepoint_UPS`
- Region: `westus`
- Container Apps environment: `env`
- ACR: `envacr4aeiga5jlu6sc`
- Key Vault: `keyvault-4aeiga5jlu6sc`

## Constraints

- Do not store real credentials, secrets, or tokens in this document.
- Do not invent alternate Azure resource names for the baseline environment.

## Open items

- Confirm that `ShippingOptions.ValidateOnStart()` remains guarded for local and Development execution paths.
- Confirm AppHost still references both `keyVault` and `appConfig` resources for `MyAspireApp.ApiService`.
- If any authoritative FDD exists outside the repository, manually sync this update after repository review.

## Verification and pre-deploy checks

Before deployment:

1. Run `aspire deploy --environment Development`.
2. Confirm AppHost injects the expected `keyvault` and `appconfig` references.
3. Confirm `GET /config-check` returns presence flags only.
4. Recreate `Ups--ClientSecret` in Key Vault if needed.