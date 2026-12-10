# ExpenseTracker (Azure)

Control de gastos personal: presupuesto semanal, gastos fijos, historial, estadísticas, lectura de tickets con IA y registro automático de pagos desde el iPhone (Wallet + notificaciones de CommBank).

Migración de [ControlGastos](https://github.com/polhidalgo/controlgastos) (Next.js + Vercel) a **ASP.NET Core (.NET 10) + React**, desplegado en **Azure App Service (F1, gratis)**. Usa **la misma base de datos Neon (PostgreSQL)** que ControlGastos: las dos apps ven y escriben los mismos gastos.

| Parte | Tecnología |
|---|---|
| API | ASP.NET Core 10 minimal APIs, EF Core 10 + Npgsql (PostgreSQL) |
| Base de datos | Neon (compartida con ControlGastos) |
| Web | React 19, Vite, TypeScript, Tailwind 4, Recharts |
| IA | Groq (OpenAI-compatible): visión para tickets, texto para categorías y notificaciones |
| Tests | xUnit + `WebApplicationFactory` (EF InMemory, reloj y IA falsos) |
| CI/CD | GitHub Actions → Azure App Service |

La app React se compila dentro de `src/ExpenseTracker.Api/wwwroot`, así que **una sola App Service** sirve la web y la API.

## Estructura

```
src/ExpenseTracker.Api/     API + estáticos (Program.cs, Endpoints/, Domain/, Data/, Services/)
src/web/                    React (Vite) → compila a ../ExpenseTracker.Api/wwwroot
tests/ExpenseTracker.Tests/ Tests de dominio y de endpoints
infra/                      main.bicep (infraestructura) + scripts de configuración inicial
.github/workflows/          Build, test, Bicep y deploy
```

## Endpoints

| Método | Ruta | Uso |
|---|---|---|
| GET | `/api/dashboard` | Semana actual (gastos, presupuesto, fijos prorrateados) |
| POST / DELETE | `/api/expenses`, `/api/expenses/{id}` | Alta y borrado manual |
| GET | `/api/history` | Totales por semana (excluye la actual) |
| GET | `/api/stats?months=6` | Resumen mensual por categoría |
| GET / PUT | `/api/settings` | Presupuesto semanal |
| GET / POST / DELETE | `/api/recurring` | Gastos fijos (quincenal / mensual) |
| POST | `/api/analyze` | Foto o captura → categoría, importe y fecha (multipart `image`) |
| POST | `/api/wallet` | Atajos de iOS (Bearer `WALLET_TOKEN`) |
| GET | `/api/health` | Health check |

En Azure todo exige iniciar sesión con Microsoft excepto `/api/wallet` (su propio token) y `/api/health`. Fechas y semanas se calculan en hora de **Brisbane** (`Australia/Brisbane`), no en UTC.

## Base de datos (Neon)

El esquema **lo gestiona ControlGastos** (Drizzle, `db/schema.ts`). Esta app **no tiene migraciones** y nunca modifica tablas: solo mapea las existentes en `Data/AppDbContext.cs`.

| Tabla | Columnas |
|---|---|
| `expenses` | `id` uuid, `category`, `price` numeric(10,2), `date` date, `description`, `entry_type` enum, `week_start` date, `created_at` timestamp |
| `settings` | `id` int (fila única 1), `weekly_budget` numeric(10,2), `updated_at` timestamp |
| `recurring_expenses` | `id` uuid, `name`, `amount` numeric(10,2), `frequency` enum, `category`, `created_at` timestamp |

- Enums de PostgreSQL `entry_type` (`photo, screenshot, manual, wallet, bank`) y `frequency` (`biweekly, monthly`), mapeados con `MapEnum` en `Program.cs`.
- Los `timestamp` son *without time zone* y guardan **UTC** (por eso `Npgsql.EnableLegacyTimestampBehavior` en `Program.cs`).

**Cambiar el esquema:** primero en ControlGastos (`db/schema.ts` + migración de Drizzle), después actualizar `Entities.cs` y `AppDbContext.cs` aquí. Si añades un valor a un enum, añádelo también al enum de C#.

## Desarrollo local

Requisitos: **.NET 10 SDK** (si tienes otro SDK más nuevo, instala también el 10), Node 22.

1. En Neon crea una rama de pruebas (p. ej. `dev`, desde `production`) para no tocar datos reales y copia su cadena de conexión en formato **.NET** (ver [Cadena de conexión](#cadena-de-conexión)).
2. Guarda los secretos con *user secrets* (fuera del repo):

   ```bash
   dotnet user-secrets set "ConnectionStrings:Default" "Host=...;Database=neondb;Username=...;Password=...;SSL Mode=Require" --project src/ExpenseTracker.Api
   dotnet user-secrets set "GROQ_API_KEY" "gsk_..." --project src/ExpenseTracker.Api   # opcional
   ```

   Sin `GROQ_API_KEY` no hay IA: la categoría queda en "Other" y las notificaciones se leen con regex. En local `WALLET_TOKEN` es `dev-token` (`appsettings.Development.json`).

3. Arranca:

   ```bash
   dotnet run --project src/ExpenseTracker.Api      # API en http://localhost:5080
   cd src/web && npm install && npm run dev         # Web en http://localhost:5173 (proxy /api → 5080)
   ```

   Alternativa: `npm run build` en `src/web` y la API sirve también la web en http://localhost:5080.

Tests: `dotnet test` (no necesitan base de datos).

## Configuración

En Azure todo lo aplica el Bicep en cada deploy a partir de secrets y variables de GitHub (**Settings → Secrets and variables → Actions**). No cambies nada en el portal: el siguiente deploy lo sobrescribe.

| En la app | Origen en GitHub | Descripción |
|---|---|---|
| `ConnectionStrings:Default` | secret `DATABASE_CONNECTION_STRING` | Neon, rama `production`, formato .NET y **sin comillas** |
| `GROQ_API_KEY` | secret `GROQ_API_KEY` | API key de Groq |
| `WALLET_TOKEN` | secret `WALLET_TOKEN` | Token de los atajos del iPhone |
| Inicio de sesión | variable `AUTH_CLIENT_ID` + secret `AUTH_CLIENT_SECRET` | Lo crea `infra/setup-auth.sh`; sin ellos no hay login |
| Azure (OIDC) | secrets `AZURE_CLIENT_ID`, `AZURE_TENANT_ID`, `AZURE_SUBSCRIPTION_ID`; variables `AZURE_RESOURCE_GROUP`, `AZURE_WEBAPP_NAME` | Los crea `infra/setup-azure.sh` |

Para cambiar un valor: `gh secret set NOMBRE` y relanza el workflow (`gh workflow run "Build and deploy" --ref main`). `GROQ_MODEL` y `GROQ_TEXT_MODEL` son opcionales (por defecto `qwen/qwen3.8-27b`).

### Cadena de conexión

Npgsql **no acepta** el formato URL (`postgresql://...`) de `DATABASE_URL`. En Neon → **Connect** → elige el formato **.NET**, o conviértela a mano:

```
postgresql://USUARIO:PASSWORD@HOST/neondb?sslmode=require&channel_binding=require
→ Host=HOST;Database=neondb;Username=USUARIO;Password=PASSWORD;SSL Mode=Require;Channel Binding=Require
```

Funciona tanto con el host directo como con el `-pooler`.

## Despliegue en Azure (gratis)

La infraestructura está en `infra/main.bicep` y la despliega GitHub Actions en cada push a `main`: compila, pasa los tests, inicia sesión en Azure por **OIDC** (sin contraseñas), aplica el Bicep (plan **F1 gratis** + Web App Linux .NET 10 + login), publica la app y hace un smoke test. Los PRs solo compilan y testean.

Todo es gratis: App Service F1, la identidad y permisos de Azure, Entra ID (login), los despliegues ARM y GitHub Actions en un repo público.

### Configuración inicial (una sola vez)

Requisitos: `brew install azure-cli`, `az login` con la cuenta dueña de la suscripción y `gh` con la cuenta dueña del repo.

1. **Suscripción**: si es Free Trial y da error de cuota (`SubscriptionIsOverQuotaForSku`), pásala a **Pay-As-You-Go** (soporte *Basic*, gratis) y pide en **Quotas** 1 instancia de **F1 App Service instances** en Australia East. Crea una alerta en **Cost Management → Budgets** (5 al mes, avisos al 20 % y 100 %).
2. **Azure + GitHub**: crea el resource group, la identidad que usa GitHub Actions y guarda los secrets de la app (te los pide sin mostrarlos):

   ```bash
   APP_NAME=expensetracker-pol ./infra/setup-azure.sh
   ```

3. **Inicio de sesión**: registra la app en Entra ID y te da acceso:

   ```bash
   APP_NAME=expensetracker-pol ./infra/setup-auth.sh
   ```

4. Push a `main` (o **Actions → Build and deploy → Run workflow**). La app queda en `https://expensetracker-pol.azurewebsites.net`.

### Quién puede entrar

- Solo usuarios **de tu directorio de Entra ID** y **asignados** a la app "ExpenseTracker (expensetracker-pol)". Cualquier otra cuenta ve un error de acceso de Microsoft y nunca llega a la app.
- Añadir a alguien (p. ej. tu pareja) con su email; recibe una invitación de Microsoft, la acepta una vez y entra con ese email (cuenta Microsoft o código por email):

  ```bash
  APP_NAME=expensetracker-pol ./infra/add-user.sh su@email.com
  ```

  Es gratis: los invitados cuentan como usuarios activos mensuales de Entra External ID y los primeros 50.000 al mes no se cobran.
- Quitar acceso: **Entra ID → Enterprise applications → ExpenseTracker (expensetracker-pol) → Users and groups** → elimina la asignación.
- El login lo hace la propia app (OpenID Connect, `src/ExpenseTracker.Api/Auth/SignIn.cs`), no App Service Authentication: su cookie es solo de sesión y iOS la borra cada vez que cierra la app de la pantalla de inicio. La sesión dura **30 días desde el último uso** (cookie persistente). **Settings → Sign out** (`/logout`) cierra la sesión y abre el selector de cuentas de Microsoft.
- iPhone: abre la web en Safari → Compartir → **Añadir a pantalla de inicio** (usa el icono y el `manifest.webmanifest`). Si cambia el icono, borra el acceso y vuelve a añadirlo.
- El client secret caduca a los 2 años: vuelve a ejecutar `setup-auth.sh` y relanza el workflow.

### iPhone

En los dos atajos (Transaction y Notification) el paso **Get Contents of URL** apunta a:

```
https://expensetracker-pol.azurewebsites.net/api/wallet
```

POST con cabecera `Authorization: Bearer <WALLET_TOKEN>`. Esta ruta no pide login de Microsoft.

### Logs

```bash
az webapp log config -g rg-expensetracker -n expensetracker-pol --docker-container-logging filesystem   # una vez
az webapp log tail   -g rg-expensetracker -n expensetracker-pol
```

Cada llamada de los atajos deja una línea `[wallet] <status> <mensaje> {...}`.

## Mantenerlo gratis

- El plan está fijado a **F1** en `main.bicep`: no lo cambies ni escales desde el portal (un plan de pago se cobra por horas).
- No añadas desde el portal Application Insights, Storage, Key Vault, deployment slots, dominios propios, certificados de pago ni planes de pago de Defender for Cloud.
- Activa MFA en Azure y GitHub: quien controle esas cuentas podría crear recursos de pago.
- Si dejas de usar la app: `az group delete -n rg-expensetracker --yes` (borra todo; los datos siguen en Neon y el Bicep lo recrea, repitiendo `setup-azure.sh`).

## Límites del plan gratuito

- **App Service F1**: 60 min de CPU al día, 1 GB de RAM, 1 GB de disco, sin SLA y sin *Always On*. Tras un rato sin uso la app se descarga y la primera petición tarda unos segundos más. Si se agotan los 60 min de CPU, la app se detiene hasta el día siguiente (no cobra).
- **Neon (free)**: el compute se suspende sin uso y se reactiva normalmente en menos de un segundo; las horas de compute del plan se comparten con ControlGastos.
