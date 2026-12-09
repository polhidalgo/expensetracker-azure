# ExpenseTracker (Azure)

Control de gastos personal: presupuesto semanal, gastos fijos, historial, estadísticas, lectura de tickets con IA y registro automático de pagos desde el iPhone (Wallet + notificaciones de CommBank).

Migración de [ControlGastos](https://github.com/polhidalgo/controlgastos) (Next.js + Neon + Vercel) a **ASP.NET Core (.NET 10) + React**, desplegado en **Azure App Service (F1, gratis)** con **Azure SQL Database (oferta gratuita)**.

| Parte | Tecnología |
|---|---|
| API | ASP.NET Core 10 minimal APIs, EF Core 10 (SQL Server) |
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

## Desarrollo local

Requisitos: .NET 10 SDK, Node 22, Docker (para SQL Server).

```bash
# 1. SQL Server local
docker run -e ACCEPT_EULA=Y -e MSSQL_SA_PASSWORD=Your_strong_password1 \
  -p 1433:1433 -d mcr.microsoft.com/mssql/server:2025-latest

# 2. API en http://localhost:5080 (aplica las migraciones al arrancar)
export GROQ_API_KEY=gsk_...        # opcional: sin ella no hay IA (categoría "Other", regex para notificaciones)
dotnet run --project src/ExpenseTracker.Api

# 3. Web en http://localhost:5173 (proxy /api → 5080)
cd src/web && npm install && npm run dev
```

Tests: `dotnet test`

Nueva migración tras cambiar entidades:

```bash
dotnet tool install -g dotnet-ef
dotnet ef migrations add <Nombre> -p src/ExpenseTracker.Api -o Data/Migrations
```

## Configuración

| Clave | Dónde | Descripción |
|---|---|---|
| `ConnectionStrings:Default` | Connection string `Default` (tipo SQLAzure) | Conexión a Azure SQL |
| `GROQ_API_KEY` | App setting | API key de Groq |
| `WALLET_TOKEN` | App setting | Token que envían los atajos del iPhone |
| `GROQ_MODEL` | App setting (opcional) | Modelo de visión, por defecto `qwen/qwen3.8-27b` |
| `GROQ_TEXT_MODEL` | App setting (opcional) | Modelo de texto, por defecto igual que `GROQ_MODEL` |
| `RUN_MIGRATIONS` | App setting (opcional) | `false` para no migrar al arrancar |

## Despliegue en Azure (gratis)

### 1. Base de datos: Azure SQL (oferta gratuita)

1. Portal de Azure → **Create a resource → SQL Database**.
2. En el banner **"Want to try Azure SQL Database for free?"** pulsa **Apply offer**.
3. Resource group: crea uno, p. ej. `rg-expensetracker`. Database name: `expensetracker`.
4. Server → **Create new**: nombre único (p. ej. `sql-expensetracker-pol`), región **Australia East**, autenticación **Use SQL authentication**, usuario y contraseña de administrador (guárdalos).
5. **Behavior when free limit reached: Auto-pause the database until next month** (así nunca cobra).
6. Pestaña **Networking**: Connectivity method **Public endpoint** y **Allow Azure services and resources to access this server = Yes**.
7. **Review + create**.
8. Cuando termine: base de datos → **Connection strings → ADO.NET (SQL authentication)**, copia la cadena, pon tu contraseña y cambia `Connection Timeout=30` por `Connection Timeout=60` (la base de datos gratuita se pausa sola y tarda unos segundos en despertar).

La oferta incluye cada mes 100.000 vCore-segundos, 32 GB de datos y 32 GB de backups, sin caducidad.

### 2. Web: App Service F1

1. **Create a resource → Web App**.
2. Mismo resource group. Nombre único (p. ej. `expensetracker-pol` → `https://expensetracker-pol.azurewebsites.net`).
3. Publish: **Code**. Runtime stack: **.NET 10 (LTS)**. Operating system: **Linux**. Región: **Australia East**.
4. Pricing plan: crea uno nuevo y elige **Free F1**.
5. Desactiva Application Insights si te lo ofrece (opcional) → **Review + create**.
6. En la Web App → **Settings → Environment variables**:
   - Pestaña **App settings**: `GROQ_API_KEY`, `WALLET_TOKEN`.
   - Pestaña **Connection strings**: nombre `Default`, valor la cadena del paso 1.8, tipo **SQLAzure**.
   - **Apply** y confirma.
7. **Settings → Configuration → General settings**: activa **SCM Basic Auth Publishing Credentials** → Save.
8. **Overview → Download publish profile**.

### 3. GitHub Actions

En el repo → **Settings → Secrets and variables → Actions**:

- **Secrets → New repository secret**: `AZURE_WEBAPP_PUBLISH_PROFILE` = contenido completo del fichero `.PublishSettings`.
- **Variables → New repository variable**: `AZURE_WEBAPP_NAME` = nombre de la Web App (p. ej. `expensetracker-pol`).

Después, **Actions → Build and deploy → Run workflow** (o cualquier push a `main`). Sin esa variable el workflow compila y pasa los tests pero se salta el deploy.

Comprobación: `https://<tu-app>.azurewebsites.net/api/health` → `{"ok":true}`. Las tablas se crean solas en el primer arranque; si la base de datos estaba pausada y falló, reinicia la Web App.

Logs: Web App → **Monitoring → App Service logs → Application logging (Filesystem)** y luego **Log stream**. Cada llamada de los atajos deja una línea `[wallet] <status> <mensaje> {...}`.

### 4. iPhone

En los dos atajos (Transaction y Notification) cambia solo la URL del paso **Get Contents of URL**:

```
https://<tu-app>.azurewebsites.net/api/wallet
```

Mismo método (POST), cabecera `Authorization: Bearer <WALLET_TOKEN>` y mismo cuerpo JSON que antes.

## Límites del plan gratuito

- **App Service F1**: 60 min de CPU al día, 1 GB de RAM, sin *Always On*: tras un rato sin uso la app se descarga y la primera petición tarda más.
- **Azure SQL gratuita**: se pausa tras un periodo sin uso; la primera consulta la despierta (EF Core reintenta automáticamente). Si se agotan los vCore-segundos del mes, queda pausada hasta el mes siguiente.
- Primera petición tras inactividad = arranque de la app + reanudación de la base de datos: puede tardar bastante. Si un atajo falla por timeout, el log lo mostrará y se puede volver a ejecutar.
