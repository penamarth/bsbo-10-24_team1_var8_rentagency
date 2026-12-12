# Архитектура исполняемой модели

`RentAgency.Cli` — консольный .NET 10 проект, который исполняет один детерминированный по шагам сквозной сценарий на свежем состоянии в памяти. EF Core, SQLite, ASP.NET MVC, Identity, HTTP и файловое хранилище удалены; результаты между запусками не сохраняются.

## Слои

- **Domain**: `Housing`, `Listing`, `RentalRequest`, `RentalAgreement`, `Complaint` и их правила. `Listing` — корень жизненного цикла объявления; `Housing` хранится отдельно. Сообщения принадлежат одной заявке, подтверждения и отзывы — договорённости, история решений — жалобе или объявлению.
- **Storage**: `InMemoryDatabase` и коллекционные `UserDirectory`, `HousingStorage`, `ListingStorage`, `RentalStorage`, `ComplaintStorage`; `HousingStorage` обслуживает каталог жилья, а `ListingStorage` — поиск опубликованных объявлений, очередь модерации и доступ по идентификатору.
- **Application**: `ListingService`, `RequestService`, `RentalService`, `ComplaintService` и вызываемый CLI фасад `RentAgencySystem`.
- **Scenarios**: `ScenarioRunner` создаёт акторов, собирает объектный граф и проигрывает сквозной CLI-сценарий.

## Ранжирование результатов поиска

`ListingStorage` отвечает за общие фильтры опубликованных объявлений, а `ListingService` применяет к отфильтрованному результату выбранную `IListingSortStrategy`. В CLI-сценарии один и тот же набор объявлений показывается по цене, дате создания или числу комнат; стратегия меняет только порядок, не условия и состав поиска.

Контексты на UML-диаграмме — логические границы внутри одного CLI-процесса. Межконтекстные ссылки передаются как ID: Accounts предоставляет `IUserLookup`, а Housing & Listings — `IListingGateway`, который отдаёт `PublishedListingReference` и принимает только нужные команды. Rentals и Complaints не обращаются напрямую к `UserDirectory` или `ListingStorage`. `IExecutionTrace` пишет входы в реальные методы, поэтому вывод программы служит трассой вызовов, а не заранее составленным примером.

## Запуск и проверки

Из каталога `source-code`:

```bash
just run
just test
```

Тесты xUnit проверяют вывод сквозного запуска и доменные ограничения. Данные сценария создаются заново при каждом вызове.
