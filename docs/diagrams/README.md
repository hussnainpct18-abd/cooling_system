# Diagrams

These diagrams show the system **as it is built**. They were made on 28 Dec 2026 from the source code, the
`.csproj` files and `information_schema` of a fresh MySQL 8.4 database (all 18 DbUp scripts applied).

| Diagram | Picture | Edit (draw.io) | Vector | Text (Mermaid) |
|---|---|---|---|---|
| Component diagram | [PNG](component-diagram.png) | [drawio](component-diagram.drawio) | [SVG](component-diagram.svg) | [mmd](sources/component-diagram.mmd) |
| Entity relationship diagram | [PNG](erd.png) | [drawio](erd.drawio) | [SVG](erd.svg) | [mmd](sources/erd.mmd) |
| Application architecture | [PNG](application-architecture.png) | [drawio](application-architecture.drawio) | [SVG](application-architecture.svg) | [mmd](sources/application-architecture.mmd) |
| Classes: alerts and rule engine | [PNG](class-diagrams/alerts-rule-engine.png) | – | – | [mmd](class-diagrams/alerts-rule-engine.mmd) |
| Classes: weather ingestion | [PNG](class-diagrams/weather-ingestion.png) | – | – | [mmd](class-diagrams/weather-ingestion.mmd) |
| Classes: stock | [PNG](class-diagrams/stock.png) | – | – | [mmd](class-diagrams/stock.mmd) |

**Colours** in the component, architecture and class diagrams: blue = frontend, yellow = API, purple = Worker,
green = Application and Domain, orange = Infrastructure, grey = database, white with a dashed border = external.
The ERD colours its tables by topic instead; its legend explains them.

## Component diagram
![Component diagram](component-diagram.png)

It shows the running parts and what flows between them. There are three areas: the client side, our server side and
the external systems. Our server side has two processes, the API and the Worker, and both run the same Application
code. The red numbers 1 to 8 tell the main story, from the scheduler tick to a person who resolves an alert. Thick
arrows are the scheduled run, thin arrows are other calls, and dashed arrows are manual triggers. The yellow note
explains why weather is fetched per city and not per room.

## Entity relationship diagram
![Entity relationship diagram](erd.png)

It shows every table, every column and every foreign key of the database. PK is a primary key, FK a foreign key and
UK a unique key (alone or as part of a combined key). A `?` after the type means the column may be NULL. The crow's
foot is on the "many" side, and the text on the line is the foreign key column. Two short bars mean a parent is
required; a bar with a circle means the parent is optional. The yellow numbers link a table to a design decision.

## Application architecture
![Application architecture](application-architecture.png)

It shows the layers of the code and the main classes in each layer. A solid arrow means "depends on" or "calls". A
dashed arrow with a hollow triangle means "implements this interface". Infrastructure arrows point up, because
Infrastructure implements interfaces that belong to the Application layer. The pink path follows one alert request
through all the layers. The red arrow marks three API classes that use Infrastructure types directly.

One more small shortcut is not drawn: `WeatherFetchWorker` catches `MySqlException` from MySqlConnector, to log a
clear message when the tables do not exist yet.

## Class diagrams
- **[Alerts and rule engine](class-diagrams/alerts-rule-engine.png):** `AlertEvaluationService` runs three static
  helpers in order: `RoomConditions` (limits), `AlertRules` (findings) and `AlertLifecycle` (decision).
- **[Weather ingestion](class-diagrams/weather-ingestion.png):** the Worker and the manual API call use the same
  `IWeatherIngestionService`. The provider can be Open-Meteo or the offline fake.
- **[Stock](class-diagrams/stock.png):** `RoomsController` has the stock endpoints. `StockRepository` calculates the
  stock from the movements.

Return types are shortened: the code returns `Task<...>`, and services wrap results in `ServiceResult<...>`.

## Edit and export again
1. Open a `.drawio` file in [diagrams.net](https://app.diagrams.net/) or in draw.io Desktop. Every box and arrow
   can be edited.
2. In the editor, use **File → Export as → PNG** (zoom 200 %, border 10), and the same for SVG. Save over the old file.
3. Or use the draw.io Desktop command line in this folder:

```bash
drawio -x -f png -s 2 -b 10 -o component-diagram.png component-diagram.drawio
drawio -x -f svg -b 10 --theme light --embed-svg-fonts false -o component-diagram.svg component-diagram.drawio
```

Class diagrams come from Mermaid (3800 wide for alerts, 3600 for weather; use `-s 2` instead of `--size` for stock):

```bash
npx -y @mermaid-js/mermaid-cli -i class-diagrams/alerts-rule-engine.mmd -o class-diagrams/alerts-rule-engine.png --size 3800 -b white
```

The `.drawio` and `.mmd` files are separate, so change both when the design changes.

## Older files
[weather-ingestion-flow.md](weather-ingestion-flow.md) is still valid (a sequence diagram of one run).
`component-diagram.md`, `erd.md`, `application-architecture.md` and the `png/` folder are earlier versions. The
pictures in `png/` are out of date (for example, the component picture says the rule engine is not built).
