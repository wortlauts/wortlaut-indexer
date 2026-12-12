# wortlaut-indexer

Part of [Wortlaut](https://github.com/wortlauts/wortlaut), a search engine over German Bundestag speeches.

The indexer reads the official plenary protocols (XML), splits them into speeches and writes them to Elasticsearch. It is the only component that writes to the index, and it owns the index template and the document schema.

## Requirements

- .NET 10 SDK
- Docker, for the local Elasticsearch and for the integration tests

## Quick start

Start Elasticsearch and Kibana with the stack from [wortlaut-infra](https://github.com/wortlauts/wortlaut-infra):

```powershell
docker compose -f ../wortlaut-infra/compose/dev/compose.yaml up -d --wait
```

Download the protocols of a legislative period and import them:

```powershell
dotnet run --project src/Wortlaut.Indexer -- download --legislative-period 21
dotnet run --project src/Wortlaut.Indexer -- import --legislative-period 21
```

To keep the index current afterwards, run the sync. It fetches the protocols that are new or were corrected and does not keep any XML files:

```powershell
dotnet run --project src/Wortlaut.Indexer -- sync
```

Then search in Kibana (http://localhost:5601, Dev Tools):

```text
GET speeches/_search
{
  "query": { "match": { "text": "Digitalisierung" } },
  "highlight": { "fields": { "text": {} } }
}
```

## Commands

| Command | Purpose |
| --- | --- |
| `download --legislative-period <n> [--target <dir>]` | Download the protocols of period 19, 20 or 21 into `data/protocols`. Files that are already present are skipped. |
| `import [--legislative-period <n>] [--source <dir>] [--elasticsearch <url>] [--elasticsearch-username <user>] [--index <name>] [--alias <name>]` | Parse the protocols in the source directory and write their speeches to Elasticsearch. |
| `sync [--legislative-period <n>] [--recheck-last <n>] [--from <date>] [--to <date>] [--elasticsearch <url>] [--elasticsearch-username <user>] [--index <name>] [--alias <name>]` | Read the protocol list of the Bundestag and import what is new or was corrected, straight from the source, and log the result. |

When Elasticsearch has security enabled, pass `--elasticsearch-username` (or set `ELASTICSEARCH_USERNAME`) and put the password into the `ELASTICSEARCH_PASSWORD` environment variable. The password is never taken from the command line, so it does not show up in the process list.

The Elasticsearch URL can also be set with the `ELASTICSEARCH_URL` environment variable.

Imports are idempotent: every speech has a stable id and a content hash, and only new or changed speeches are written. A run over unchanged protocols writes nothing. Speeches that are no longer part of their protocol are removed from the index (unless the protocol has no speech at all, which points to a broken file).

## Sync

`sync` keeps the index current. It reads the list of protocols of one legislative period (default: 21, the current one) from the Bundestag Open Data page and fetches

- every protocol whose session is not in the index yet, and
- the newest `--recheck-last` protocols again (default 10), because protocols are corrected after the session.

Each fetched protocol is parsed and compared with the index by content hash. New speeches are added, changed ones updated, speeches that a corrected protocol no longer contains are removed, and unchanged protocols write nothing.

| Option | Effect |
| --- | --- |
| `--legislative-period <n>` | the period to synchronise (19, 20 or 21, default 21) |
| `--recheck-last <n>` | how many of the newest protocols are checked again besides the new ones (default 10) |
| `--all` | check every protocol of the period (about 100 MB for period 21). Use it sparingly, see below |
| `--from <date>`, `--to <date>` | check only protocols of sessions in this range (format `yyyy-MM-dd`, either one is enough), for example `sync --legislative-period 20 --from 2024-01-01` |

A protocol that cannot be fetched or parsed is reported and skipped. The other protocols are still imported and the command ends with exit code 1. The Bundestag is asked politely: one protocol at a time with a pause of one second. The page has a bot protection, and many requests in a short time (for example repeated runs with `--all`) can make it answer with a challenge page instead of data. The list comes from an undocumented endpoint, so the command treats an empty list, a list that has fewer protocols than the page announces, and an error response as errors instead of as "nothing new".

Run it by hand or on a schedule. The production stack runs it once a day, see [wortlaut-infra](https://github.com/wortlauts/wortlaut-infra).

### Log events

Besides the console output, `sync` writes its results to the central log, the Elasticsearch data stream `wortlaut-logs`. The data stream and its template belong to wortlaut-infra, which also builds Kibana dashboards from these events. If the log cannot be written, the sync warns on the console and carries on. A run writes one `sync.protocol` event per checked protocol and one `sync.run` event at the end (also when the run breaks off). `event.outcome` is `success` or `failure`.

| Field | Content |
| --- | --- |
| `@timestamp`, `service.name`, `log.level`, `event.action`, `event.outcome`, `message` | common to all events (`service.name` is `indexer`) |
| `sync.run_id` | ties the events of one run together |
| `sync.legislative_period` | the synchronised period |
| `sync.session` | session of a protocol (`sync.protocol` only) |
| `sync.speeches_total` | speeches in the protocol (`sync.protocol` only) |
| `sync.speeches_added`, `sync.speeches_updated`, `sync.speeches_removed` | counts per protocol or, in a `sync.run` event, per run |
| `sync.protocols_checked`, `sync.protocols_failed`, `sync.duration_ms` | totals of a run (`sync.run` only) |
| `error.message` | the reason of a failure |

## What a document looks like

One document is the text of one speaker within one `rede` of a protocol, with the reactions during these words. The index is `speeches-v1`, read through the alias `speeches`. The mapping is strict and lives in [schema/index-template.json](schema/index-template.json); the decisions behind it are in [ADR 0004](https://github.com/wortlauts/wortlaut/blob/main/docs/adr/0004-speech-document-model.md).

| Field | Content |
| --- | --- |
| `id` | `<period>-<session>-<number>`, for example `21-108-00600` |
| `legislative_period`, `session`, `date` | origin and time |
| `agenda_item` | title of the agenda item |
| `delivery` | `plenary` or `written_statement` |
| `speaker` | `id`, `name`, `faction`, `role` |
| `text` | full text, German analyzer; sub-field `text.exact` for exact phrases |
| `reactions` | nested: `type` (`applause`, `laughter`, `heckle`, `objection`), `source`, `text` |
| `word_count` | to normalise trends |
| `source_url` | link to the original protocol (PDF) |
| `rights` | `license`, `attribution`, `allowed_actions` |
| `content_hash` | SHA-256 of the document, used for idempotent imports |

Notes on the source format are in [docs/source-format.md](docs/source-format.md).

## Container

The `Dockerfile` builds a small image that runs the same commands. `sync` needs no volume. Mount one at `/data` for the downloaded protocols of `download` and `import`:

```powershell
docker build -t wortlaut-indexer .
docker run --rm -v protocols:/data wortlaut-indexer download --legislative-period 21 --target /data
docker run --rm -v protocols:/data -e ELASTICSEARCH_PASSWORD wortlaut-indexer import --source /data --elasticsearch http://host.docker.internal:9200
docker run --rm -e ELASTICSEARCH_URL=http://host.docker.internal:9200 -e ELASTICSEARCH_PASSWORD wortlaut-indexer sync
```

## Development

```powershell
dotnet build
dotnet test
```

The integration tests start a real Elasticsearch with Testcontainers and need Docker. They carry the trait `Category=Integration`.

```text
src/Wortlaut.Indexer/     the CLI
  Parsing/                protocol XML to speeches
  Indexing/               Elasticsearch store and the import
  Sources/                the protocol source (Bundestag listing and download)
  Sync/                   which protocols to fetch, the sync run and its log events
  Logging/                writing events to the central log
  Cli/                    command definitions
  Model/                  the document model
schema/                   index template, published with every release
tests/                    unit and integration tests
testdata/                 small sample protocols and the official DTD
docs/                     notes on the source format
```

## Known limitations

- The words of the presiding officer and questions of other members during a speech are not indexed yet.
- Members of the government (chancellor, ministers) have no `speaker.faction`, because the protocols do not state one for them. Filtering by faction therefore misses their speeches until the member master data is used.
- Applause is attributed to the phrase of the protocol (for example `CDU/CSU sowie bei Abgeordneten der SPD`), not split into single groups.
- Periods before 19 are not supported. Their protocols have a different format.

## Data

Source data are official works of the Bundestag and not protected by copyright. See [testdata/README.md](testdata/README.md) for sources.

## Licence

The code is released under the [MIT licence](LICENSE). The protocol texts it processes are official works of the Bundestag, see [Data](#data).
