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
.github/workflows/          Build, test y deploy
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

Fechas y semanas se calculan en hora de **Brisbane** (`Australia/Brisbane`), no en UTC.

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

| Clave | En Azure | Origen (Vercel) | Descripción |
|---|---|---|---|
| `ConnectionStrings:Default` | Connection string `Default`, tipo **Custom** | `DATABASE_URL` convertida | Neon, rama `production` |
| `GROQ_API_KEY` | App setting | `GROQ_API_KEY` | API key de Groq |
| `WALLET_TOKEN` | App setting | `WALLET_TOKEN` (*sensitive*: cópialo del atajo del iPhone) | Token de los atajos |
| `GROQ_MODEL` | App setting (opcional) | — | Modelo de visión, por defecto `qwen/qwen3.8-27b` |
| `GROQ_TEXT_MODEL` | App setting (opcional) | — | Modelo de texto, por defecto igual que `GROQ_MODEL` |

### Cadena de conexión

Npgsql **no acepta** el formato URL (`postgresql://...`) de `DATABASE_URL`. En Neon → **Connect** → elige el formato **.NET**, o conviértela a mano:

```
postgresql://USUARIO:PASSWORD@HOST/neondb?sslmode=require&channel_binding=require
→ Host=HOST;Database=neondb;Username=USUARIO;Password=PASSWORD;SSL Mode=Require;Channel Binding=Require
```

Funciona tanto con el host directo como con el `-pooler`.

## Despliegue en Azure (gratis)

### 1. Web App (App Service F1)

1. Portal de Azure → **Create a resource → Web App**.
2. Resource group nuevo (p. ej. `rg-expensetracker`). Nombre único (p. ej. `expensetracker-pol` → `https://expensetracker-pol.azurewebsites.net`).
3. Publish: **Code**. Runtime stack: **.NET 10 (LTS)**. Operating system: **Linux**. Región: **Australia East** (Sídney, la misma zona que Neon `ap-southeast-2`).
4. Pricing plan: nuevo, **Free F1**.
5. Application Insights: desactivado (opcional) → **Review + create**.

### 2. Variables de entorno

Web App → **Settings → Environment variables**:

- Pestaña **App settings → + Add**: `GROQ_API_KEY` y `WALLET_TOKEN` (mismos valores que en Vercel).
- Pestaña **Connection strings → + Add**: nombre `Default`, valor la cadena .NET de la rama **production**, tipo **Custom**.
- **Apply** → **Confirm** (la app se reinicia).

Azure las inyecta como variables de entorno (`CUSTOMCONNSTR_Default` llega al código como `ConnectionStrings:Default`).

### 3. GitHub Actions

1. Web App → **Settings → Configuration → General settings**: activa **SCM Basic Auth Publishing Credentials** → Save.
2. **Overview → Download publish profile**.
3. Repo en GitHub → **Settings → Secrets and variables → Actions**:
   - **Secrets**: `AZURE_WEBAPP_PUBLISH_PROFILE` = contenido completo del fichero `.PublishSettings`.
   - **Variables**: `AZURE_WEBAPP_NAME` = nombre de la Web App.
4. **Actions → Build and deploy → Run workflow** (o push a `main`). Sin esa variable el workflow compila y pasa los tests pero se salta el deploy.

Comprobación: `https://<tu-app>.azurewebsites.net/api/health` → `{"ok":true}`, y la web debe mostrar los mismos gastos que ControlGastos.

Logs: Web App → **Monitoring → App Service logs → Application logging (Filesystem)** y luego **Log stream**. Cada llamada de los atajos deja una línea `[wallet] <status> <mensaje> {...}`.

### 4. iPhone

En los dos atajos (Transaction y Notification) cambia solo la URL del paso **Get Contents of URL**:

```
https://<tu-app>.azurewebsites.net/api/wallet
```

Mismo método (POST), cabecera `Authorization: Bearer <WALLET_TOKEN>` y mismo cuerpo JSON. Como la base de datos es la misma, puedes volver a la URL de Vercel en cualquier momento sin perder nada.

## Límites del plan gratuito

- **App Service F1**: 60 min de CPU al día, 1 GB de RAM, sin *Always On*: tras un rato sin uso la app se descarga y la primera petición tarda unos segundos más.
- **Neon (free)**: el compute se suspende sin uso y se reactiva normalmente en menos de un segundo; las horas de compute del plan se comparten con ControlGastos.
