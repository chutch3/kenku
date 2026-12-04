## Contributing

If you want to contribute, please feel free to fork and create a Pull-Request!

### General rules (Codestyle)

- Use explicit types for your variables. This improves readability.
    - **DO**
      ```csharp
      Series[] zyx = Object.GetAnotherThing(); //I can see that zyx is an Array, without digging through more code
      ```
    - **DO _NOT_**
      ```csharp
      var xyz = Object.GetSomething(); //What is xyz? An Array? A string? An object?
      ```

- Indent your `if` and `for` blocks
    - **DO**
      ```csharp
      if(true)
        return false;
      ```
    - **DO _NOT_**
      ```csharp
      if(true) return false;
      ```
      <details>
        <summary>Because try reading this</summary>

        ```csharp
        if (s.StartsWith("http://", StringComparison.OrdinalIgnoreCase) || s.StartsWith("https://", StringComparison.OrdinalIgnoreCase)) return s;
        ```

      </details>

- When using shorthand, _this_ improves readability for longer lines (at some point just use if-else...):
```csharp
bool retVal = xyz is true
    ? false
    : true;
```
```csharp
bool retVal = xyz?
    ?? abc?
    ?? true;
```

### If you want to add a new source connector:

1. Copy one of the existing connectors in `API/Sources/Manga/` or `API/Sources/Comics/`, or start from scratch and inherit from
   `API.Sources.SeriesSource` (override `SearchManga`, `GetMangaFromUrl`, `GetMangaFromId`,
   `GetChapters`, and `GetChapterImageUrls` for page-reader sources).
2. Register it in `API/ApplicationServiceCollectionExtensions.cs` as
   `services.AddSingleton<SeriesSource, YourConnector>();`. It is then picked up everywhere connectors
   are injected — search, discovery rails, and downloads. Connectors are DI services, not database
   entities, so no discriminator or migration is needed.

### Database and EF Core

Kenku is using a **code-first** EF-Core approach. If you modify the database(context) schema you need to create a migration.

###### Configuration Environment-Variables:

| variable          | default-value    |
|-------------------|------------------|
| POSTGRES_HOST     | `kenku-pg:5432` |
| POSTGRES_DB       | `postgres`       |
| POSTGRES_USER     | `postgres`       |
| POSTGRES_PASSWORD | `postgres`       |

The core series/chapter schema (entities, relationships, and legacy table names) is documented as a
Mermaid ER diagram in [`docs/SCHEMA.md`](docs/SCHEMA.md).

### A broad overview of where is what:

- `Program.cs`, `StartupTasks.cs`, `ServiceCollectionExtensions.cs`, `ApplicationServiceCollectionExtensions.cs`, `NamedSwaggerGenOptions.cs` Application entry point, startup (migrations, seeding), dependency-injection registration and Swagger configuration
- `Catalog/` The series aggregate and its endpoints; `SeriesService` (add, move to library, delete, rollup, metadata refresh); `Covers/` (cover download and cache) and `Metadata/` (enrichment from Metron and MyAnimeList)
- `Sources/` Finding series outside Kenku: the `SeriesSource` base class, the `Global` aggregator, `SearchController`, and the connectors split into `Manga/` and `Comics/`. Each content provider is one class: `MangaDex` (a source that also searches candidates and reads a series' volume map), `AniListClient` (discover rails and candidate search) and `WikipediaClient` (volume lists). They go through the shared rate limiter
- `Torrents/` The whole torrent pipeline: `Indexers/` (Torznab, aggregate search, release selection), `Mylar/` (the Prowlarr sync endpoint), `QBittorrent/`, the torrent acquirer, its download, finalization and completion reconcilers, the indexer-backed source, and `AddTorrents()` which registers the whole module
- `Chapters/` Chapters and their endpoints; `ChapterService` (syncing a source's chapter list), thumbnails, and `Acquisition/` (page-list and archive acquirers, download state, the download jobs)
- `Library/` File libraries, `LibraryService` (file moves, reorganize and layout changes, removing untracked archives) and library servers (`Kavita/`, `Komga/`); `Layout/` for on-disk layout
- `Volumes/` `VolumeService` (volume listing, manual assignment, bundle requests, the unresolved dashboard, resolving a series' volumes) with `ColorVolumeHeuristic` and `VolumeBundler` behind it (resolving a series' volumes includes linking it to its MangaDex entry and applying the MangaDex and Wikipedia volume maps), and `Matching/` (`CandidateRanker`, the ranked candidates for picking a match by hand, and the metadata source endpoints)
- `Discovery/` Discover rails (`Reddit/`)
- `Notifications/`, `History/`, `Admin/`, `Settings/` Notifications, the action log, the manual "run it now" endpoints with the schedules and the Cleanup job (which calls each domain's cleanup), application settings
- `Jobs/` The job queue and engine: store, dispatcher, handler and reconciler registries, backoff, periodic tasks, and the queue endpoint
- `Platform/` Shared infrastructure: `Http/` (request strategies, challenge solving, rate limiting), `Auth/`, the clock, the shared DTO base types, and the version endpoint
- `Schema/**`, `Migrations/**` Entity-Framework schema definitions and migrations

Each capability keeps its controllers, `Dtos/`, request/response records, services, job handlers and reconcilers together, with the clients for the external systems it talks to in a subfolder.

Tests mirror these folders: a test for `Volumes/VolumeBundler.cs` lives in `Tests.Unit/Volumes/`, and entity-to-DTO mapper tests sit beside their capability. Shared test infrastructure (the application factory, the Postgres fixture, fakes) stays at the project root or in `Tests.Support`.

### How to test locally

In the Project root a `docker-compose.local.yaml` file will spin up a Postgres Database with the correct settings.
The [launchsettings.json](https://github.com/chutch3/kenku/blob/main/API/Properties/launchSettings.json) will take care of the ENV vars for the API.
