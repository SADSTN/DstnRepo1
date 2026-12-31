# DstnRepo1

## Design and architecture documentation

- Functional Design Document: `docs/FDD.md`
- Technical Design Document: `docs/TDD.md`
- UPS shipping architecture baseline: `_bmad-output/epic-ups-shipping-estimates/arch-epic-ups-shipping-estimates/arch-epic-ups-shipping-estimates.md`

## Current configuration and security model

`MyAspireApp.ApiService` now separates secrets from non-secret metadata:

- **Azure Key Vault** stores credentials only. Secret names use `--` and bind into configuration with `:`. Example: `Ups--ClientSecret` maps to `Ups:ClientSecret`.
- **Azure App Configuration** stores non-secret metadata such as `Ups:ClientId`, `Ups:BaseUrl`, optional `Ups:TokenUrl`, and `SharePoint:SiteUrl`.

The API startup is defensive for local and cloud execution:

- Azure Key Vault loading is guarded so local startup still works when Aspire has not injected the `keyvault` connection.
- Azure App Configuration loading is guarded on `Endpoints:AppConfiguration` or `ConnectionStrings:appconfig`.
- `GET /config-check` reports configuration presence flags only and never returns secrets or raw values.

## Dependency notes

`MyAspireApp.ApiService` explicitly pins the Azure App Configuration packages used to resolve the recent `NU1605` downgrade conflict:

- `Microsoft.Extensions.Configuration.AzureAppConfiguration` `8.6.1`
- `Azure.Data.AppConfiguration` `1.11.0`

## Azure baseline

When documenting the already-provisioned baseline, use the current names only:

- Resource group: `RG_Aspire_Sharepoint_UPS`
- Region: `westus`
- Container Apps environment: `env`
- ACR: `envacr4aeiga5jlu6sc`
- Key Vault: `keyvault-4aeiga5jlu6sc`

Do not record real secret values, credentials, or raw tokens in repository documentation.

## Remaining pre-deploy checks

- Run `aspire deploy --environment Development` and verify AppHost wiring plus runtime configuration injection.
- Recreate the `Ups--ClientSecret` secret in Key Vault if it was deleted or rotated during troubleshooting.
- Reconfirm local/development behavior for `ShippingOptions.ValidateOnStart()` and keep AppHost references to `keyVault` and `appConfig` intact.

## Manual sync note

If a functional or technical design document also exists outside this repository, such as in Google Drive or another shared documentation system, sync these repo changes there manually after review.