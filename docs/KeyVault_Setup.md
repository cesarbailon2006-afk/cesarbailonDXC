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
  --sku standard
```

> Por defecto el Vault se crea con **RBAC** (es lo recomendado por Microsoft). En Portal lo veras como "Control de acceso basado en rol de Azure (recomendado)" en la pestana "Configuracion de acceso". Las casillas de "Acceso a los recursos" (VMs, ARM, Disk Encryption) **NO** las marques: son para casos especificos que no aplican a este proyecto.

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

## 4. Autorizar la Managed Identity en el Key Vault (RBAC)

El Key Vault necesita permitir que esa identidad lea secretos. Con RBAC esto se hace asignando un **rol**, no una "Access Policy".

El rol que necesita el App Service es **`Key Vault Secrets User`**: permite `Get` y `List` de secretos, nada mas (no puede crear ni borrar). Es el principio de menor privilegio.

Portal:
- Key Vault > **Access control (IAM)** > **+ Add** > **Add role assignment**.
- Role > selecciona **Key Vault Secrets User**.
- Members > **Managed identity** > selecciona tu App Service por nombre.
- Review + assign.

CLI:
```bash
# Conseguir el resource ID del Vault una sola vez
VAULT_ID=$(az keyvault show --name kv-projectdxc --query id -o tsv)

# Asignar rol a la Managed Identity (repetir con distinto principalId por cada App Service)
az role assignment create \
  --role "Key Vault Secrets User" \
  --assignee <principalId del App Service> \
  --scope $VAULT_ID
```

Puedes autorizar **varias** Managed Identities en el mismo Vault — una por desarrollador — sin que se pisen. El mismo comando se repite con distinto `--assignee`.

> **Para tu propio acceso desde Visual Studio o `az login`**: necesitas tambien rol sobre el Vault. Para administrar secretos completos asignate **`Key Vault Secrets Officer`** (Get, List, Set, Delete) a tu cuenta personal con el mismo comando, cambiando `--assignee` por tu user object id (`az ad signed-in-user show --query id -o tsv`).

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

- **`AccessDenied` o `Forbidden` al arrancar**: la Managed Identity no tiene el rol `Key Vault Secrets User` en el Vault. Repite paso 4. Las asignaciones de rol RBAC pueden tardar 1-2 minutos en propagarse.
- **La app sigue usando el connection string viejo**: el App Service cachea settings; verifica en **Configuration** que `KeyVault__Uri` este guardado y **reinicia** el App Service.
- **Secretos actualizados y no se ven**: el provider recarga cada 30 minutos (`ReloadInterval`). Reinicia el App Service para forzar recarga inmediata.
- **`appsettings.Development.json` no existe**: copia `appsettings.Development.example.json` y rellena tus valores.
