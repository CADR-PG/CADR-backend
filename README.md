# 🧠 CADR Backend

**CADR Backend** is the server-side part of the [CADR](https://github.com/CADR-PG) project — a robust application for collaborative asset management and real-time scene editing for 3D game development teams.

The frontend repository is here: [CADR Frontend](https://github.com/CADR-PG/CADR-front)

---

## 🌐 Production Access

API documentation and the live production instance are available at:

👉 [https://api.cadr.studio/docs/](https://api.cadr.studio/docs/)

---

## ⚙️ Technologies

The project is written in **C#** using **.NET 11** and **ASP.NET Core** framework.

Technologies and services used:

* 🧩 **.NET 11**
* 🚀 **ASP.NET Core**
* 🗄️ **Entity Framework Core**
* 🐘 **PostgreSQL**
* ☁️ **Azure Storage**

---

## 🧰 Running the Project Locally

### 🔐 Setting up HTTPS Certificates (one-time)

Before the first run, local development HTTPS certificates need to be configured.
Documentation: [ASP.NET Core – Docker HTTPS setup](https://learn.microsoft.com/en-us/aspnet/core/security/docker-https?view=aspnetcore-11.0)

#### Linux / macOS:

```bash
dotnet dev-certs https --clean
dotnet dev-certs https -ep ${HOME}/.aspnet/https/aspnetapp.pfx -p dev
dotnet dev-certs https --trust
```

#### Windows:

```powershell
dotnet dev-certs https --clean
dotnet dev-certs https -ep %USERPROFILE%/.aspnet/https/aspnetapp.pfx -p dev
dotnet dev-certs https --trust
```

### 🐳 Running the Project with Docker

From the project root directory:

```bash
docker compose -f tools/docker/docker-compose.yml up -d --build
```

Local development links:
- CADR API (HTTP): http://localhost:8080/
- mailpit (email & SMTP testing): http://localhost:8025/

### API startup (all environments, including production)

Each host validates its settings during registration. Production hosts load Key Vault (`KeyVaultName`) and Azure Monitor before registering modules. The API needs OAuth credentials, JWT, SMTP, Stripe (`SecretApiKey`, `WebhookSecret`, absolute `SuccessUrl` and `CancelUrl`) and `Shared:SnowflakeId:GeneratorId` (0–1023, unique per running generator). Supply missing Development credentials through user secrets or environment variables. The broker only needs `Payments:Stripe:SecretApiKey` for Stripe. LocalSetup needs neither Stripe nor Service Bus.

The API and LocalSetup each register one `BlobServiceClient` via `AddBlobStorage()` using `AzureSettings` (`Azure:StorageAccountConnectionString`).

Before accepting requests, the API applies pending EF Core migrations for all modules in registration order (Users first). It then runs `IModule.InitializeInfrastructureAsync` to create missing Blob containers: `project-assets-files` and `games-snapshots` (private), and `community-avatars` (public blob reads). Existing containers and their access policies are not changed. The API does not seed demo data or set development CORS rules.

`AddApiMessaging()` and `AddBrokerMessaging()` configure the host-specific Wolverine policies. `IModule.RegisterApi` configures Wolverine publishing routes and declares broker subscriptions. Each `BrokerSubscription` defines the topic, subscription name and session requirement for both hosts. With `Shared:Messaging:AutoProvision` enabled (default), Wolverine creates the missing Service Bus queue `payments.commands`, topics and subscriptions on startup, even when the broker is offline. Only the broker consumes its subscriptions and manages its own retry/response queues. The API listens to its own real-time subscription.

The API identity needs PostgreSQL migration privileges, permission to create Blob containers and the Service Bus `Manage` claim. A migration or container creation failure prevents startup. Deploy schema changes compatible with older replicas still running during a rolling update.

### Local setup

`cadr.local-setup` is a one-shot job. It waits for PostgreSQL and Azurite, applies all module migrations, creates the blob containers, configures blob CORS for `http://localhost:5173` and `https://localhost:5173`, then seeds the same dataset on every run. **Exited (0) is expected.** The API, message broker and Functions worker wait for successful completion. The job does not need Stripe, Service Bus or API credentials.

A fresh instance includes 24 accounts with profiles and wallets, avatars, friends, an invitation, chat, 23 projects, 22 published games and 21 entries in Alice's library. The 20 extra projects reuse the two example scenes for pagination testing.

Use `alice@example.com` / `TestPassword123!` to explore **Skyline** and **Sandbox**, or `charlie@example.com` with the same password to edit **Copper Cube**. `diana@example.com` is confirmed; `bob@example.com` is deliberately unconfirmed. The scenes demonstrate static geometry and cameras, not complete games.

```bash
# Prepare only the local database and storage (no API or messaging).
docker compose -f tools/docker/docker-compose.yml up --build -d cadr.local-setup
docker compose -f tools/docker/docker-compose.yml logs -f cadr.local-setup

# Re-run the job against running infrastructure.
docker compose -f tools/docker/docker-compose.yml run --rm cadr.local-setup
```

When running the API from an IDE, setup is optional unless you want demo data and local Blob CORS. With PostgreSQL (`cadr`, local port 5432) and Azurite (port 10000) already running:

```bash
DOTNET_ENVIRONMENT=Development dotnet run --project src/LocalSetup
```

The job fills in missing data and blobs without resetting existing accounts, projects or blob contents. An email belonging to a different account ID is a conflict, not permission to overwrite that account. For a completely fresh instance, `docker compose -f tools/docker/docker-compose.yml down -v` **deletes all Compose volumes, including local work and Mailpit data**.

Each host builds its module list with calls such as `new UsersModule(builder)`. These register the module's database and shared providers before host-specific services (`RegisterApi`, `RegisterMessageBroker` or `RegisterFunctions`). `LocalSetup` uses only the shared registrations. To add a database, call `builder.AddModuleDbContext<TContext>(Name)` in the module's constructor, reference the module in `LocalSetup.csproj`, and add it to `ModuleRegistration.cs` in migration order. The shared `InitializeInfrastructure` method migrates `IEnumerable<DbContext>` in registration order (Users before Community), using the same scoped instances as the seeders. Registering infrastructure alone does not run migrations.

`src/LocalSetup/Data/DatabaseSeedData.cs` defines all database seed data, including accounts. Avatars, scenes and textures live in `src/LocalSetup/Data/Blobs/`. `src/LocalSetup/` owns the local CORS configuration and demo data. Each seeder in `Seeders/` shares a file with its `*LocalData` records. The host uses `InternalsVisibleTo` to reuse internal contexts and services without exposing them publicly. `LocalSetupRunner` in `src/LocalSetup/LocalSetupRunner.cs` calls static seeders with explicit dependencies and data from a single `static readonly DatabaseSeedData` field. Seeders require no DI container. The order is: accounts first, then profile and wallet synchronization, community data, projects and finally games. Published snapshots use the original fixtures rather than copying later edits from the project. Run `tools/docker/test-local-setup.sh` to test fresh startup, repeat startup and recovery after storage loss in disposable containers. It does not use your local Compose volumes.

---

## 🧩 Modules

### 👤 `users`
User management, authentication, and session handling:

- login / registration
- session based on **Access JWT** (http-only cookie)
- session refresh using **Refresh JWT**
- logout (removing tokens from cookies)
- retrieve user data (identity only - names and display name live in the `community` user profile)
- change email + confirmation email
- password change (after login)
- resend email confirmation

---

### 📁 `projects`
Project management module (currently linked to `users` module, planned to be separated):

- add a project (name, description)
- edit project details
- fetch user project list (with pagination)
- fetch raw scene file
- save raw scene file

---

## 📨 Messaging between modules

Modules communicate asynchronously with **integration events** (contracts live in `src/modules/<Module>/Contracts` under the `<Module>.Contracts` namespace) using
[Wolverine](https://wolverinefx.net/) and **Azure Service Bus** topics (one subscription per consuming module):

- **`API`** publishes events through Wolverine's **transactional outbox** (`IDbContextOutbox<TDbContext>`) - the event is committed in the same transaction as the business data,
- **`MessageBroker`** (separate process) listens to subscriptions and runs Wolverine **message handlers** (durable inbox, EF Core transactional middleware, retries).

Each process keeps its outbox/inbox in its own PostgreSQL schema (`wolverine_api`, `wolverine_message_broker`).
Modules register their handlers in `IModule.RegisterMessageBroker`.

Events carry identifiers only - consumers fetch current data through the public module APIs in `<Module>.Contracts`
(e.g. `Users.Contracts.IUsersProvider`), which can be injected into message handlers.

| Event | Publisher | Topic | Consumers |
|-------|-----------|-------|-----------|
| `UserRegistered` (`UserId` only) | `users` (registration, first Google/GitHub login) | `users.user-registered` | `community` – fetches the user with `IUsersProvider`, creates user profile (display name = email part before `@`) & default settings |

Configuration (`Shared:Messaging`):
- `AzureServiceBusConnectionString` – required (`Development` and `Docker` use the emulator from `docker-compose.yml`),
- `AzureServiceBusManagementConnectionString` – required only by the emulator,
- `AutoProvision` (default `true`) – creates topics/subscriptions/queues on startup (requires the `Manage` claim).

---

## 📡 Real-time notifications (Server-Sent Events)

`GET /community/events` (authorized, `EventSource` with `withCredentials: true`) streams events of the current user.
The first event is `ready` - reload the state through the REST API after receiving it (events missed while disconnected are not replayed),
`heartbeat` is sent every 20 s. Every event has an `id` and JSON `data`.

| Event | Recipients | Data |
|-------|------------|------|
| `chat.created` | both users of a new direct chat | `ChatReadModel` of the recipient |
| `chat.joined` | group creator & members, members added (or re-added) later | `ChatReadModel` of the recipient |
| `chat.message.created` | active chat participants (including the author) | `chatId`, `clientMessageId`, `message` (with `sender`) |
| `chat.message.updated` | active chat participants | `chatId`, `message` |
| `chat.message.deleted` | active chat participants | `chatId`, `messageId`, `deletedBy`, `deletedAt` |
| `chat.message.pinned` | active chat participants | `chatId`, `pin`, `eventMessage` |
| `chat.message.unpinned` | active chat participants | `chatId`, `messageId`, `unpinnedBy` |
| `chat.read-state` | active chat participants | `chatId`, `readState` |

How it works with many API instances:

- the API publishes `RealtimeNotification` (recipients + serialized event) after the changes are committed - **best effort**, without the outbox
  (the sending endpoint is buffered in memory, nothing is stored in the message store),
- topic `community.realtime-notifications` has **one subscription per API instance** (`api-realtime-{instanceId}`, created on startup,
  deleted by Azure Service Bus after 5 minutes of inactivity), so every instance receives every notification,
- the Wolverine handler runs **in the API only** (excluded from the message broker) and writes the event to the `Channel` of every SSE connection
  of the recipients connected to that instance - notifications for users not connected to the instance are ignored,
- the listener is not durable, no retries (an error discards the notification), messages expire after 30 s.

The API creates its subscription on startup, so its Azure Service Bus credentials need the **`Manage`** claim and `Shared:Messaging:AutoProvision` has to be enabled.

Configuration (`Community:Realtime`, all optional): `InstanceId` (default: random, max 37 characters), `HeartbeatInterval`,
`ConnectionBufferCapacity` (a client that does not keep up is disconnected), `MessageTimeToLive`.

---

## 🖼️ User avatars

- `PUT /user-profile/avatar` – `multipart/form-data` with the field `file`: JPEG, PNG or WebP, at most **5 MB** and 4096 × 4096 px,
  at most **2 changes a day** (separately from name/note edits, removing is not limited) – errors `UserProfile.InvalidAvatar` (400),
  `UserProfile.AvatarTooLarge` (413, requests far over the limit are cut off by Kestrel with an empty 413), `UserProfile.AvatarChangeLimitReached` (429),
- `DELETE /user-profile/avatar`.

The image is validated and processed **synchronously in the API** (SkiaSharp): the center square, with the EXIF orientation applied, is encoded again as
a **512 × 512 WebP** without metadata (no EXIF/GPS, no data appended to the file) and stored as `community-avatars/{userId}.webp`
(overwritten on every change). The profile keeps `HasAvatar`, `AvatarChangedAt` (last upload) and `AvatarChangesCount` (uploads on that UTC day).

Profile summaries (`UserProfileSummaryReadModel` – friends, chats, messages, SSE events…) and `GET /user-profile` contain `avatarUrl`:
the public URL of the blob, built from the storage account connection string (`Azure:StorageAccountConnectionString`), with the version
`?v={AvatarChangedAt in Unix ms}` – Blob Storage ignores it, but a changed avatar gets a new URL, so blobs are served with
`Cache-Control: public, max-age=31536000` (a CDN has to include the query string in the cache key).

To create `community-avatars` with **anonymous read access to blobs** (`Blob` access level), enable `AllowBlobPublicAccess` on the storage account. If using a private origin with a CDN, pre-create the container and configure delivery separately.

---

## ⏱️ Scheduled jobs (Azure Functions)

**`FunctionsWorker`** is an Azure Functions host (isolated worker, .NET 11) that references the modules.
Functions are defined **in the modules** (`src/modules/<Module>/Functions/*Function.cs`), their dependencies are registered in `IModule.RegisterFunctions`.

| Function | Module | Trigger | Description |
|----------|--------|---------|-------------|
| `Community-SynchronizeUserProfiles` | `community` | timer `0 0 0 * * *` (daily, 00:00 UTC) | creates missing user profiles & default settings for every user of the `users` module (idempotent reconciliation - safety net for lost/dead-lettered `UserRegistered` events) |

Running locally: [Azure Functions Core Tools](https://learn.microsoft.com/azure/azure-functions/functions-run-local) (`func start` in `src/FunctionsWorker`) with Azurite (`AzureWebJobsStorage=UseDevelopmentStorage=true`), or the `cadr.functions-worker` service in `docker-compose.yml`.
A timer function can be triggered manually with `POST /admin/functions/<name>` (master key required). In Docker:

```bash
# the first request with any key makes the host generate its keys
docker exec cadr-functions-worker curl -s -X POST localhost/admin/functions/Community-SynchronizeUserProfiles -H "x-functions-key: x" -d '{}'
KEY=$(docker exec cadr-functions-worker cat /azure-functions-host/Secrets/host.json | jq -r .masterKey.value)
docker exec cadr-functions-worker curl -s -X POST localhost/admin/functions/Community-SynchronizeUserProfiles -H "x-functions-key: $KEY" -H "Content-Type: application/json" -d '{}'
```

---

## 🔧 Planned Refactor

### Refactoring and Future Development:
- separate `projects` module from `users`
- change project storage → **Azure Blob Storage**
- update CI/CD and Azure deployment process
- implement custom **discriminated unions** using `generic type`
- improve email client security
- add new **integration tests**
- (optional) implement **HATEOAS**