# Configuracion de Azure Key Vault

Esta guia cubre los pasos para sacar los secretos (connection string de SQL, TenantId/ClientId de Azure AD, URL de la API Python) de `appsettings.json` y leerlos en tiempo de ejecucion desde un Azure Key Vault.

## Resumen

- **En local (desarrollo)**: los secretos viven en `appsettings.Development.json` (ya gitignoreado). No necesitas Key Vault para debugar.
- **En Azure (produccion / pruebas)**: la App Service tiene una Managed Identity que lee los secretos del Vault. No se sube ningun secreto al codigo ni al `.pubxml`.

## 1. Crear el Key Vault (una sola vez)

En Azure Portal o CLI. Ejemplo con CLI:

```bash
az group show --name Proyecto_Excel  # verifica que exista
az keyvault create \
  --name kv-projectdxc \
  --resource-group Proyecto_Excel \
  --location spaincentral \
  --sku standard \
  --enable-rbac-authorization false
```

> Usamos Access Policies (no RBAC) porque es mas simple anadir nuevas identidades desde portal.

## 2. Subir los secretos

Nombres de secretos (el `--` se mapea a `:` en `IConfiguration`):

| Nombre en Key Vault                  | Clave en config                           |
|--------------------------------------|-------------------------------------------|
| `ConnectionStrings--DefaultConnection` | `ConnectionStrings:DefaultConnection`    |
| `AzureAd--TenantId`                  | `AzureAd:TenantId`                        |
| `AzureAd--ClientId`                  | `AzureAd:ClientId`                        |
| `ApiComentario--BaseUrl`             | `ApiComentario:BaseUrl`                   |

Desde CLI:

```bash
az keyvault secret set --vault-name kv-projectdxc \
  --name ConnectionStrings--DefaultConnection \
  --value "Server=tcp:sqlt1.database.windows.net,1433;Initial Catalog=Project_DXC;User ID=...;Password=...;Encrypt=True;TrustServerCertificate=False;Connection Timeout=30;"

az keyvault secret set --vault-name kv-projectdxc --name AzureAd--TenantId --value "93f33571-550f-43cf-b09f-cd331338d086"
az keyvault secret set --vault-name kv-projectdxc --name AzureAd--ClientId --value "117d468a-d757-45ce-b5ac-1e58f608f223"
az keyvault secret set --vault-name kv-projectdxc --name ApiComentario--BaseUrl --value "https://apicomentario-bybxabevb6gkg6am.spaincentral-01.azurewebsites.net/"
```

## 3. Activar Managed Identity en cada App Service

Cada App Service donde publiques la app necesita su propia identidad. Esto lo haces **una vez por App Service**, no una vez total.

Desde Portal:
1. Entra al App Service (ej. tu `AplicacionValidacionesOsman`).
2. **Identity > System assigned** > **Status: On** > Save.
3. Copia el **Object (principal) ID** que aparece — lo usaras en el paso 4.

Desde CLI:

```bash
az webapp identity assign --name AplicacionValidacionesOsman --resource-group Proyecto_Excel
# Devuelve un JSON con "principalId"
```

## 4. Autorizar la Managed Identity en el Key Vault

El Key Vault necesita permitir que esa identidad lea secretos:

Portal:
- Key Vault > **Access policies** > **Create**.
- Permissions > **Secret permissions** > marcar `Get` y `List`.
- Principal > buscar por el *principal ID* del paso 3 o por el nombre del App Service.
- Review + Create.

CLI:
```bash
az keyvault set-policy --name kv-projectdxc \
  --object-id <principalId del App Service> \
  --secret-permissions get list
```

Puedes autorizar **varias** App Services en el mismo Vault — una por desarrollador — sin que se pisen. El mismo comando se repite con distinto `--object-id`.

## 5. Configurar la URI del Vault en cada App Service

El codigo solo activa Key Vault si encuentra la setting `KeyVault:Uri`. Por cada App Service:

Portal:
- App Service > **Configuration** > **Application settings** > **New application setting**.
- Name: `KeyVault__Uri` (el doble underscore equivale a `:` en ASP.NET Core).
- Value: `https://kv-projectdxc.vault.azure.net/` (el del paso 1).
- **Save** y **Continue** (eso reinicia el site).

CLI:
```bash
az webapp config appsettings set --name AplicacionValidacionesOsman \
  --resource-group Proyecto_Excel \
  --settings KeyVault__Uri=https://kv-projectdxc.vault.azure.net/
```

## 6. Publicar

No toques los secretos en el repo. Los `.pubxml` de cada desarrollador son independientes:

- Tu compañero sigue publicando a su App Service original con **su** `.pubxml` — solo necesita que su Managed Identity este tambien autorizada en el Vault (paso 4) y su App Service tenga `KeyVault:Uri` (paso 5).
- Tu creas un nuevo perfil (`Properties/PublishProfiles/Osman-Test.pubxml`) apuntando a tu App Service de pruebas. Repites los pasos 3, 4 y 5 para ese nuevo servicio.

## 7. Local sin Key Vault

En desarrollo el archivo `appsettings.Development.json` (gitignoreado) contiene los secretos y el proyecto los lee por jerarquia normal (`ASPNETCORE_ENVIRONMENT=Development`). Si el campo `KeyVault:Uri` esta vacio, el codigo nunca intenta conectar al Vault.

Si prefieres **tambien** usar Key Vault en local, asegurate de hacer `az login` con una cuenta autorizada (paso 4) y define la env var:

```bash
# PowerShell
$env:KeyVault__Uri = "https://kv-projectdxc.vault.azure.net/"
dotnet run
```

`DefaultAzureCredential` usara tu sesion de Visual Studio / Azure CLI para autenticarse.

## 8. Troubleshooting

- **`AccessDenied` al arrancar**: la Managed Identity no tiene `Get/List` en el Vault. Repite paso 4.
- **La app sigue usando el connection string viejo**: el App Service cachea settings; verifica en **Configuration** que `KeyVault__Uri` este guardado y **reinicia** el App Service.
- **Secretos actualizados y no se ven**: el provider recarga cada 30 minutos (`ReloadInterval`). Reinicia el App Service para forzar recarga inmediata.
- **`appsettings.Development.json` no existe**: copia `appsettings.Development.example.json` y rellena tus valores.
