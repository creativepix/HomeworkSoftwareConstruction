# AI Report

## Этап 1. Два API для хранения и анализа артефактов

### Участвовавшие ИИ-роли

- `KPO_CS_PROGRAMMER` — проектирование деталей в заданных границах, реализация, тестирование и фактическая проверка API.

### Полный полученный промпт

```text
Ты начинаешь работу над ДЗ3. От тебя требуется:
Сделать этап 1 ДЗ3 в C:\hsecxx\HomeworkSoftwareConstruction\hw3. Работать только в этом каталоге, Git не использовать
. Создать три проекта на .NET 10 и добавить их в VyshBuild.slnx:
FileStorageService - только хранение и выдача файлов/артефактов
BuildService - только анализ "на сборку", хранение отчётов и
 выдача отчётов
VyshBuild.Tests - тесты сервисов

API FileStorageService:
POST /artifacts принимает файл и возвращает 201 с ArtifactId, безопасным именем, размером и временем сохранения
GET /artifacts/{id} возвращает сведения о файле или 404
GET /artifacts/{id}/content возвращает содержимое файла или 404
корень хранилища задаётся через Storage:RootPath
пустой файл также сохраняется - для его оценки будет BuildService

API BuildService
:
POST /reports принимает artifactId, studentName, assignmentId и файл, проверяет его, сохраняет BuildReport и возвращает 201
GET /reports/{id} возвращает отчёт или 404
GET /assignments/{assignmentId}/reports возвращает отчёты по заданию
отчёт содержит id, ArtifactId, StudentName, AssignmentId, CreatedAt, Success, Status и Details

Как осуществляется проверка файлов:
файлы-пустышки (пустые, из пробелов/энтеров и тд.) не проходят
одиночный непустой файл .cs, .java, .kt, .go, .py, .c, .cpp, .asm проходит
zip должен открываться и содержать исходник из списка выше
вот инструкции по тому, как проверять, что данный zip-архив должен компилироваться каким-то языком: C# (.cs) -> markers: [.sln, .slnx, .csproj] -> cmd: dotnet build; Java (.java) -> markers: [pom.xml, build.gradle] -> cmd: mvn compile / gradle build; Kotlin (.kt) -> markers: [build.gradle.kts, build.gradle, pom.xml] -> cmd: gradle build / mvn compile; Go (.go) -> markers: [go.mod] -> cmd: go build ./...; Python (.py) -> markers: [pyproject.toml, requirements.txt, setup.py] -> cmd: python -m py_compile; C/C++ (.c, .cpp) -> markers: [CMakeLists.txt, Makefile, .vcxproj] -> cmd: cmake --build / make / msbuild; Assembly (.asm) -> markers: [Makefile, CMakeLists.txt] -> cmd: nasm / make
битый zip, zip без исходника, zip без файла проекта и другое расширение не проходят
причины результата записываются в Details

Хранение данных
FileStorageService хранит файлы на диске, а сведения о них в json
BuildService хранит отчёты в json по пути BuildReports:FilePath
запись в память обновляется только после успешной записи на диск
для хранения использовать IArtifactStorage и IBuildReportRepository
проверку файла вынести в IBuildAnalyzer

Оба api должны иметь openapi json, /health, ответы 400 и 404 и ограничение файла 20 МБ. В Program.cs оставить настройку зависимостей (это composition root) и маршрутов, логику вынести в отдельные классы

Добавить тесты
BuildAnalyzer для пустого файла, неверного расширения, исходника, подходящего zip, zip без исходника, zip без файла проекта и битого zip
LocalArtifactStorage для записи-чтения сведений, загрузки новым обьектом
JsonBuildReportRepository для записи-чтения json и фильтра по assignmentId
проверка пустых studentName и assignmentId, неверного artifactId и ответов API 400 и 404

Выполнить команды
dotnet build VyshBuild.slnx
dotnet test VyshBuild.slnx
dotnet test VyshBuild.slnx --collect:"XPlat Code Coverage"
Запустить сервисы на разных портах с данными в hw3/TestData,проверить /health, openapi json, загрузку файла, сведения, скачивание, создание и получение отчёта, список по assignmentId, и если что-то есть еще, то и то тоже. После проверки остановить все и удалить временные данные

Записать в AI_REPORT.md этот промпт в точности (можно через просто ```text\n....```) архитектуру, изменённые файлы, тесты, покрытие, HTTP-статусы, ошибки и ограничения (бери числа и результаты из команд)
```

### Архитектура

Два независимых ASP.NET Core minimal API. `FileStorageService` владеет файлами и их метаданными через `IArtifactStorage`. `BuildService` анализирует переданный файл через `IBuildAnalyzer` и хранит отчёты через `IBuildReportRepository`. Между сервисами нет прямой ссылки проекта: `artifactId` передаётся как внешний идентификатор.

### Изменённые файлы и поведение

- `VyshBuild.slnx` — добавлены три проекта .NET 10: `FileStorageService`, `BuildService`, `VyshBuild.Tests`.
- `FileStorageService/Models/ArtifactInfo.cs` — сведения об артефакте: `ArtifactId`, безопасное имя, размер и время сохранения.
- `FileStorageService/Storage` — `StorageOptions`, порт `IArtifactStorage` и `LocalArtifactStorage`. Файл хранится на диске, метаданные — в `artifacts.json`; пустые файлы разрешены; имя очищается через `Path.GetFileName` и замену недопустимых символов. Список в памяти меняется только после успешной записи JSON.
- `FileStorageService/Program.cs` — composition root и маршруты `POST /artifacts`, `GET /artifacts/{id}`, `GET /artifacts/{id}/content`, `/health`, `/openapi/v1.json`; проверка Guid, обязательного multipart-файла и лимита 20 МБ.
- `BuildService/Models/BuildReport.cs` — `BuildReport` и результат анализа.
- `BuildService/Services` — порт `IBuildAnalyzer` и `BuildAnalyzer`. Одиночные непустые исходники поддерживаемых расширений принимаются. ZIP проверяется на корректность, непустой исходник и соответствующий project marker; `Details` содержит причину и рекомендуемую команду.
- `BuildService/Repositories` — `BuildReportsOptions`, порт `IBuildReportRepository` и JSON-реализация с фильтром по `assignmentId`; память обновляется после успешной записи файла.
- `BuildService/Program.cs` — composition root и маршруты `POST /reports`, `GET /reports/{id}`, `GET /assignments/{assignmentId}/reports`, `/health`, `/openapi/v1.json`; проверяются `artifactId`, `studentName`, `assignmentId`, файл и лимит 20 МБ.
- `appsettings.json` обоих сервисов — добавлены `Storage:RootPath` и `BuildReports:FilePath`.
- `VyshBuild.Tests` — добавлены прямые тесты анализатора и реальных файловых реализаций, а также in-memory HTTP-тесты API 201/200/400/404.

### Выполненные команды и результаты

- `dotnet build VyshBuild.slnx` — успешно, 0 предупреждений, 0 ошибок.
- `dotnet test VyshBuild.slnx` — успешно: 25 тестовых случаев пройдено, 0 не пройдено, 0 пропущено.
- `dotnet test VyshBuild.slnx --collect:"XPlat Code Coverage"` — успешно: line coverage `29.00%` (324/1117), branch coverage `12.95%` (64/494). По пакетам: BuildService — `33.16%` строк и `16.01%` ветвлений; FileStorageService — `24.28%` строк и `9.66%` ветвлений. Порог coverage в ТЗ не задан.
- Сервисы запущены одновременно на разных фактических launch-портах: FileStorageService `http://localhost:5286`, BuildService `http://localhost:5054`. Данные проверки направлены в `hw3/TestData`.
- HTTP smoke: оба `/health` — 200; оба `/openapi/v1.json` — 200; загрузка артефакта — 201; сведения — 200; скачивание — 200 и байты совпали; создание отчёта — 201; получение отчёта — 200; список задания — 200 и содержит один отчёт; неверный artifact id — 400; отсутствующий отчёт — 404.
- Дополнительный smoke: пустой файл сохранён FileStorageService со статусом 201, BuildService создал для него rejected-отчёт со статусом 201 и `Success=false`; пустой `studentName` дал 400.
- После HTTP-проверки оба процесса остановлены, `hw3/TestData` удалён и отсутствие каталога проверено.

### Ошибки и исправления

- При первом scaffold команда была запущена из родительского каталога и создала три проекта рядом с `hw3`. Созданные элементы сразу перемещены в `hw3`; дальнейшая работа выполняется только внутри требуемого каталога.
- Первый RED-запуск тестов не компилировался из-за отсутствующих `BuildAnalyzer`, `LocalArtifactStorage` и `JsonBuildReportRepository`; после реализации соответствующие тесты прошли.
- Первый тест битого ZIP выявил `ArgumentOutOfRangeException` из `ZipArchive` для очень короткого повреждённого потока. Анализатор теперь трактует и `InvalidDataException`, и ожидаемый `ArgumentException` как rejected broken ZIP; повторный запуск прошёл.
- Первая smoke-команда завершилась curl code 23 из-за вывода в `/dev/null` в текущем Windows/MSYS окружении. Проверка повторена с файлами результата внутри `TestData` и завершилась успешно.

### Ограничения

- BuildService не запускает сторонние компиляторы. Этап выполняет безопасный анализ «подходит ли структура к сборке»: для одиночного исходника проверяет расширение и содержимое, для ZIP — исходник и marker, а в `Details` сообщает предполагаемую команду.
- JSON-хранилища рассчитаны на один процесс и переписывают файл целиком; межпроцессной блокировки и восстановления повреждённого JSON нет.
- Ограничение 20 МБ применяется к HTTP multipart-запросу и длине загруженного файла. Защита от ZIP bomb по суммарному распакованному размеру в этот этап не входит.
- `artifactId` в BuildService является внешней ссылкой: сервис не обращается к FileStorageService и анализирует файл, переданный вместе с запросом.

## Этап 2. API Gateway и сценарий сдачи

### Участвовавшие ИИ-роли

- `KPO_CS_PROGRAMMER` — детализация заданной архитектуры, реализация gateway, тестирование оркестрации и Docker-проверка.

### Полный полученный промпт

```text
Теперь от тебя требуется:
Реализовать ApiGateway и сценарий сдачи через два сервиса. ApiGateway принимает файл и данные студента, сохраняет файл через FileStorageService, передаёт его в BuildService и возвращает идентификатор файла и отчёт о сборке

Добавить внешние методы ApiGateway:
POST /api/submissions
GET /api/assignments/{assignmentId}/reports
GET /api/reports/{reportId}
GET /api/artifacts/{artifactId}/content
GET /api/assignments/{assignmentId}/dashboard
GET /health
описание openapi

Для взаимодействия с сервисами добавить два HTTP-клиента и SubmissionService (это будет Facade - SubmissionService предоставляет единый сценарий сдачи и координирует последовательность Store -> Build), который управляет последовательностью сохранения и анализа файла

Обработать ошибки:
400 для неверных данных сдачи
404 для отсутствующего отчёта или файла
502 для неуспешного ответа внутреннего сервиса
503 для недоступного сервиса или превышения времени ожидания

Добавить HTML-дашборд со списком отчётов, цветами результатов и безопасным кодированием выводимых данных. В общем, чтобы красиво было и по-человечному выглядело. И одно из требований: чтобы студент загрузил работу, система сохранила файл,
 сразу прогнала проверку "похоже ли это на собираемый проект" и сформировала отчёт; преподаватель потом смотрит сводку: у кого зелёный билд, у кого красный, у кого архив из одного README, например

Подготовить три файла Dockerfile, docker-compose.yml и отдельные тома для FileStorageService и BuildService. ApiGateway опубликовать на localhost:8080, а два внутренних сервиса оставить доступными только в сети docker compose

Добавить тесты ApiGateway и оркестрации SubmissionService, включая успешные запросы, ошибки и граничные случаи. Чтобы покрытие было хотя бы по 80%

Выполнить проверки:
dotnet build VyshBuild.slnx
dotnet test VyshBuild.slnx
проверка пакетов на уязвимости
запуск и проверка docker compose

Во время проверки остановить BuildService и убедиться, что ApiGateway возвращает 503 (понятную ошибку), после чего восстановить сервис и корректно остановить контейнеры. Аналогичное падение и проверку на другом сервисе необходимо провести. По итогу, требование: чтобы при падении одного сервиса клиент видел внятную ошибку, а не вечный 500 без
 текста

Записать в AI_REPORT.md этот промпт в точности (можно через просто ```text\n....```), этап, изменённые файлы, покрытие, ошибки, результаты и ограничения в AI_REPORT.md
```

### Архитектура

`ApiGateway` является единственной внешней точкой входа. Типизированные HTTP-клиенты инкапсулируют протоколы внутренних сервисов, а `SubmissionService` реализует Facade и последовательность `Store -> Build`. Gateway не хранит данные самостоятельно.

### Изменённые файлы и поведение

- Создан проект `ApiGateway` и добавлен в `VyshBuild.slnx`; `VyshBuild.Tests` получил project reference на gateway.
- `ApiGateway/Clients` — добавлены два типизированных HTTP-клиента и контракты. Они передают multipart-файлы, читают JSON/контент и преобразуют downstream 404/неуспешный ответ/недоступность или timeout в отдельные исключения.
- `ApiGateway/Services/SubmissionService.cs` — Facade проверяет данные и лимит 20 МБ, затем строго выполняет `FileStorageService.Store -> BuildService.Build` и возвращает `ArtifactId` вместе с отчётом.
- `ApiGateway/Middleware/GatewayExceptionMiddleware.cs` — единая выдача JSON-ошибок: 400, 404, 502 и 503 с понятным полем `error`.
- `ApiGateway/Endpoints/GatewayEndpoints.cs` — внешние маршруты сдачи, отчётов, скачивания и dashboard; `Program.cs` оставлен composition root и регистрацией маршрутов.
- `DashboardRenderer` — адаптивная HTML-сводка с зелёными/красными карточками, пустым состоянием и `HtmlEncoder.Default` для student/status/details/assignment.
- Добавлены три `Dockerfile`, `docker-compose.yml`, `.dockerignore`; только gateway публикуется наружу как `8080:8080`, два сервиса доступны только внутри compose network. Определены отдельные named volumes `file_storage_data` и `build_reports_data`.
- Добавлены `SubmissionServiceTests`, `ApiGatewayTests`, `GatewayHttpClientTests`: оркестрация, валидация, 400/404/502/503, proxy, HTML encoding, пустой dashboard, timeout, unavailable и malformed/empty downstream responses.
- `coverage.runsettings` ограничивает требуемую проверку coverage кодом `ApiGateway` и исключает generated `obj`-файлы.

### Выполненные команды и результаты

- `dotnet build VyshBuild.slnx` — успешно, 0 предупреждений, 0 ошибок.
- `dotnet test VyshBuild.slnx` — успешно: 50 тестовых случаев пройдено, 0 не пройдено, 0 пропущено.
- `dotnet test VyshBuild.slnx --collect:"XPlat Code Coverage" --settings coverage.runsettings` — ApiGateway line coverage `97.61%` (327/335), branch coverage `91.04%` (61/67), оба показателя выше 80%.
- `dotnet list VyshBuild.slnx package --vulnerable --include-transitive` — уязвимых пакетов во всех четырёх проектах не найдено.
- `docker compose config` — конфигурация корректна; gateway имеет publish `8080:8080`, у внутренних сервисов host ports отсутствуют, оба named volumes присутствуют.
- `docker compose up --build -d` — все три образа успешно собраны. Запуск gateway на требуемом host port 8080 заблокирован уже работающим посторонним контейнером `sub2api`, который использует `127.0.0.1:8080`. Чужой контейнер не останавливался. Для фактической проверки тот же gateway image временно запущен в той же compose network на host port 18080; compose-файл оставлен с требуемым 8080.
- Docker smoke через gateway: `/health` 200, OpenAPI JSON 200, submission 201, report 200, assignment reports 200, artifact content 200 с совпавшими байтами, dashboard 200, неверная сдача 400. Dashboard показал зелёную карточку и HTML-кодирование пользовательских угловых скобок.
- При остановленном `build-service` submission вернул 503 с JSON `{"error":"BuildService is unavailable."}`; сервис восстановлен командой `docker compose start build-service`.
- При остановленном `file-storage` submission вернул 503 с JSON `{"error":"FileStorageService is unavailable."}`; сервис восстановлен командой `docker compose start file-storage`.
- Проверено `docker ps`: только временный gateway имел host publish; FileStorageService и BuildService показывали лишь внутренний `8080/tcp`.
- Временный gateway удалён, `docker compose down` корректно остановил и удалил контейнеры и сеть. Временный каталог `TestData` удалён; процессов/контейнеров проекта не осталось. Named volumes сохранены как требуемые постоянные хранилища.

### Ошибки и исправления

- Первый focused RED для `SubmissionServiceTests` ожидаемо не компилировался из-за отсутствующих gateway contracts и Facade. После их добавления 6/6 focused tests прошли.
- Первый `ApiGatewayTests` build не компилировался из-за отсутствующего `using Microsoft.AspNetCore.Http` для тестовых fake clients; директива добавлена, focused suite прошёл.
- Первый общий coverage включал проекты этапа 1 и generated OpenAPI source, поэтому не измерял требуемое покрытие ApiGateway. Добавлен `coverage.runsettings` с `[ApiGateway]*` и исключением `**/obj/**`; после дополнительных boundary tests получены 97.61% строк и 91.04% ветвлений.
- Первый `docker compose up` не смог привязать host port 8080 из-за постороннего контейнера `sub2api`. Образы и внутренние сервисы при этом собрались/запустились. Проверка проведена на временном host port 18080 без изменения требуемого compose-файла и без вмешательства в чужой контейнер.

### Ограничения

- Сценарий `Store -> Build` не является распределённой транзакцией: если BuildService недоступен после успешного Store, артефакт остаётся сохранённым без отчёта. API честно возвращает 503; compensating delete в FileStorageService отсутствует в текущем контракте.
- `/health` gateway проверяет работоспособность самого процесса, но не агрегирует health внутренних сервисов. Их недоступность обнаруживается при конкретном запросе и преобразуется в 503.
- HTTP-клиенты имеют timeout 10 секунд без retry, чтобы запрос не зависал и повторная отправка файла не создавала скрытые дубликаты.
- Для запуска ровно на localhost:8080 этот порт должен быть свободен. В текущем окружении он занят посторонним контейнером; `docker-compose.yml` всё равно содержит требуемое отображение `8080:8080`.

## Этап 3. Устойчивость хранилищ, API и общее покрытие

### Участвовавшие ИИ-роли

- `KPO_CS_PROGRAMMER` — исследование дефектов, TDD-исправления, расширение тестов и повторная Docker-проверка.

### Полный полученный промпт

```text
Теперь требуется:
Проверить FileStorageService и BuildService внимательнее. ApiGateway покрыт, но coverage.runsettings считает только его. Измени настройки так, чтобы в покрытие входил наш код всех трех сервисов, а файлы из obj и другой generated-код не входили. Нужно хотя бы 80% строк и веток по всему прод-коду. Не исключай сложные классы ради нужного процента

Проверь json-хранилища
повреждённый json должен давать понятный InvalidDataException
значение null вместо массива тоже должно считаться ошибкой данных
элементы null и повторяющиеся id не должны загружаться как нормальное состояние
при ошибке записи список в памяти не меняется
LocalArtifactStorage не должен оставлять сохранённый файл, если запись метадаты не удалась
JsonBuildReportRepository не должен добавлять отчёт в память, если json записать не получилось
Можно не делать универсальную библиотеку хранения. Оставь два обычных класса, небольшое повторение тут норм

Добавь тесты api двух сервисов
битый multipart не приводит к 500
запрос без файла даёт 400
неверный Guid даёт 400
отсутствующий artifact или report даёт 404
слишком большой файл отклоняется
список отчётов фильтруется по assignmentId без учёта регистра
файл есть в метадате, но пропал с диска -> content endpoint даёт 404
BuildAnalyzer тоже надо добить тестами для каждого языка из списка, который я тебе когда-то указывал
Для zip проверь подходящий marker каждого языка. Добавь случай с пустым исходником внутри zip и случай, когда marker относится к другому языку. Например Program.cs вместе с go.mod не должен считаться подходящим cs проектом

Алгоритм анализа НЕ УСЛОЖНЯЙ настоящим запуском компиляторов. Это всё ещё безопасная проверка структуры архива

Выполни
dotnet build VyshBuild.slnx
dotnet test VyshBuild.slnx
dotnet test VyshBuild.slnx --collect:"XPlat Code Coverage" --settings coverage.runsettings
dotnet list VyshBuild.slnx package --vulnerable --include-transitive

Пересобрать docker compose и проведи короткую проверку через gateway
загрузить одиночный файл
получить report
скачать artifact
получить список по assignmentId
открыть дашборд
остановить FileStorageService и получить 503
вернуть сервис и остановить compose

В AI_REPORT.md добавь этап, скопируй этот промпт, запиши найденные ошибки, изменённые файлы, число тестов, покрытие строк и веток, проверку пакетов и docker проверку
```

### Архитектура

Сохраняются три обычных сервиса и два отдельных JSON-хранилища. Изменения ограничены проверкой сохранённого состояния, безопасной фиксацией записи, API-границами и тестами; реальные компиляторы не запускаются.

### Изменённые файлы и поведение

- `coverage.runsettings` теперь включает `[ApiGateway]*,[BuildService]*,[FileStorageService]*` и исключает только generated-файлы (`obj`, `*.g.cs`, `*.generated.cs`, `AssemblyInfo.cs`). Все обычные production-классы, включая `Program`, HTTP-клиенты, анализатор и оба хранилища, входят в метрику.
- `LocalArtifactStorage.LoadMetadata` теперь преобразует malformed JSON в понятный `InvalidDataException`, отклоняет JSON `null`, null-элементы и повторяющиеся `ArtifactId`.
- `JsonBuildReportRepository.Load` симметрично отклоняет malformed JSON, JSON `null`, null-элементы и повторяющиеся report id.
- Существующий порядок фиксации записи сохранён и проверен: оба класса сначала успешно пишут JSON, затем изменяют список в памяти. `LocalArtifactStorage` при ошибке метаданных удаляет уже записанный `.bin`.
- Добавлены отдельные `SafeFormReader` в FileStorageService и BuildService. Повреждённый multipart, ошибка чтения form и превышение multipart limit теперь дают 400, а не 500. Универсальная storage-библиотека не вводилась.
- API-тесты дополнены отсутствующим файлом, malformed multipart, неверным Guid, 404, размером >20 МБ, case-insensitive assignment filter и исчезнувшим с диска content-файлом.
- `BuildAnalyzerTests` теперь проверяют одиночный исходник каждого из 8 языков и подходящий ZIP marker каждого языка, а также пустой исходник внутри ZIP и marker другого языка. Сам анализатор по-прежнему только проверяет структуру и не запускает компиляторы.
- Добавлен `JsonStorageIntegrityTests` для загрузки повреждённого состояния и транзакционности файловой записи.

### Выполненные команды и результаты

- `dotnet build VyshBuild.slnx` — успешно, 0 предупреждений, 0 ошибок.
- `dotnet test VyshBuild.slnx` — успешно: 76 тестовых случаев пройдено, 0 не пройдено, 0 пропущено.
- `dotnet test VyshBuild.slnx --collect:"XPlat Code Coverage" --settings coverage.runsettings` — успешно. Всё production-покрытие: строки `95.13%` (704/740), ветвления `90.06%` (145/161).
- Покрытие по сервисам: ApiGateway — `97.61%` строк / `91.04%` ветвлений; BuildService — `93.69%` / `92.85%`; FileStorageService — `92.21%` / `84.21%`.
- `dotnet list VyshBuild.slnx package --vulnerable --include-transitive` — уязвимых прямых или транзитивных пакетов в четырёх проектах не найдено.
- `docker compose build` — три образа пересобраны успешно.
- Из-за по-прежнему занятого посторонним контейнером host port 8080 gateway image проверен на временном host port 18080 без изменения `docker-compose.yml`; два внутренних сервиса оставались только в compose network.
- Docker smoke через gateway: health 200, загрузка одиночного `main.py` 201, report 200, artifact content 200 и байты совпали, assignment reports 200, dashboard 200.
- После `docker compose stop file-storage` новая сдача вернула 503 и `{"error":"FileStorageService is unavailable."}`. После `docker compose start file-storage` повторная сдача вернула 201, что подтвердило восстановление.
- Временный gateway удалён, `docker compose down` корректно остановил сервисы и удалил сеть; `TestData` удалён, запущенных контейнеров проекта не осталось.

### Найденные ошибки и исправления

- RED `JsonStorageIntegrityTests` показал: malformed JSON выпускал `JsonException`; JSON `null` тихо превращался в пустой список; null-элементы и дубли id загружались. Оба хранилища исправлены явной проверкой и `InvalidDataException`.
- Те же RED-тесты подтвердили, что порядок записи уже был корректным: при ошибке JSON список в памяти не менялся, а LocalArtifactStorage удалял `.bin`. Тесты учитывают Windows-вариант `UnauthorizedAccessException` при попытке писать по пути-каталогу.
- RED API-тесты показали 500 для malformed multipart и файла больше 20 МБ в обоих сервисах. Причиной было исключение из `ReadFormAsync` до ручной проверки `file.Length`. `SafeFormReader` локально преобразует ожидаемые ошибки формы в 400; повторный focused run 13/13 прошёл.
- Алгоритм ZIP не потребовал изменения: тест `Program.cs + go.mod` подтвердил, что marker другого языка не принимается; пустой исходник внутри ZIP отклоняется.

### Ограничения

- JSON-файлы по-прежнему рассчитаны на один процесс и переписываются целиком; межпроцессной блокировки и атомарной замены временного файла нет.
- `SafeFormReader` обрабатывает ожидаемые ошибки пользовательского multipart. Непредвиденные программные ошибки не скрываются общим `catch (Exception)`.
- Анализ ZIP проверяет расширения, непустое содержимое и marker соответствующего языка, но намеренно не запускает toolchain и не доказывает реальную компилируемость.
- Docker compose сохраняет требуемый publish `8080:8080`; фактическая проверка на этой машине снова использовала 18080, потому что 8080 занят не относящимся к проекту контейнером `sub2api`.

## Дополнение к этапу 3. Ошибки multipart и downstream JSON

### Полный полученный промпт

```text
Тебе требуется решить следующие проблемы:
Битый multipart в POST /api/submissions даёт 500 из-за IOException в GatewayEndpoints. Такой запрос должен давать 400 с нормальным json. Можно сделать для gateway такой же безопасный разбор формы, как в двух других сервисах. Общий catch (Exception) не добавляй
Если внутренний сервис ответил 200, но прислал битый json, gateway даёт 500 из-за JsonException. В FileStorageClient и BuildServiceClient преобразуй такую ошибку в DownstreamFailureException, чтобы клиент получил 502. Это нужно сделать для всех мест с ReadFromJsonAsync

Добавь тесты
оборванный multipart в /api/submissions -> 400
FileStorageClient получает 200 с битым json -> DownstreamFailureException
BuildServiceClient получает 200 с битым json для одного отчёта и списка -> DownstreamFailureException
запрос через gateway при битом ответе BuildService -> 502, а не 500
Существующие правила 404 и 503 не меняй. Архитектуру тоже не меняй

В AI_REPORT.md добавь дополнение к этапу 3 с этим промптом, исправлениями, инфой по тестам и результатами
```

### Изменённые файлы и поведение

- Добавлен `ApiGateway/Http/SafeFormReader.cs`, повторяющий локальный безопасный подход двух внутренних сервисов. Он перехватывает только ожидаемые `BadHttpRequestException`, `InvalidDataException` и `IOException`; общий `catch (Exception)` не добавлялся.
- `GatewayEndpoints.Submit` теперь получает форму через `SafeFormReader`. Отсутствующий или оборванный multipart преобразуется в `InvalidSubmissionException`, а существующий middleware возвращает 400 с JSON `{ "error": ... }`.
- `FileStorageClient.StoreAsync` перехватывает `JsonException` от `ReadFromJsonAsync<ArtifactDto>` и преобразует её в `DownstreamFailureException`.
- `BuildServiceClient` делает то же для обоих мест десериализации: одного `BuildReportDto` и списка `List<BuildReportDto>`. Правила downstream 404 и unavailable/timeout 503 не менялись.
- В `ApiGatewayTests` добавлены реальный оборванный multipart и запрос через gateway с настоящим `BuildServiceClient`, получающим malformed JSON. В `GatewayHttpClientTests` добавлены malformed JSON сценарии FileStorageClient, одиночного отчёта и списка.

### Тесты и результаты

- RED focused run воспроизвёл все четыре дефекта: multipart дал 500; три вызова `ReadFromJsonAsync` выпустили `JsonException`; gateway с malformed ответом BuildService дал 500.
- После исправления focused suite `ApiGatewayTests|GatewayHttpClientTests` — 22/22 пройдено.
- `dotnet build VyshBuild.slnx` — успешно, 0 предупреждений, 0 ошибок.
- `dotnet test VyshBuild.slnx` — успешно: 80 тестовых случаев пройдено, 0 не пройдено, 0 пропущено.
- `dotnet test VyshBuild.slnx --collect:"XPlat Code Coverage" --settings coverage.runsettings` — успешно: строки `94.56%` (731/773), ветвления `90.18%` (147/163).
- По сервисам после дополнения: ApiGateway `96.19%` строк / `91.30%` ветвлений; BuildService `93.69%` / `92.85%`; FileStorageService `92.21%` / `84.21%`.
- Поиск по production-коду подтвердил отсутствие общего `catch (Exception)`.

## Документационный этап. README

### Полный полученный промпт

```text
Теперь этап документационный:
Создай README.md со следующим:  архитектура, user flow, технические сценарии обмена между сервисами, алгоритм "проверки на сборку", запуск, роль ИИ (он должен ссылаться на AI_REPORT.md. Отметь, что скиллы агента будут предоставлены в папке skills и один из них - кастомный csprog. Отметь, что будет предоставлен файл SOUL.md. Отметь, какая модель с каким агентом использовалось (то есть это ты). Укажи, что архитектура создавалась пользователем (мной), реализация и сам отчёт готовились с помощью тебя и похожие нюансы). В нем также должны быть предоставлены команды для запуска и какие-то примеры и ограничения. В readme пиши только по существу

Твой README обязательно должен покрывать:
как разрезаны ответственности Store / Analyze / Gateway;
какой сценарий сдачи end-to-end (пошагово, кто кого вызывает);
что происходит, если Store или Analyze недоступен;
какой алгоритм "сборки/эвристики" выбрали и почему:
Я выбрал эвристику, когда мы смотрим на структуру, а не компилируем, то есть смотрим на:
одиночный файл проходит, если расширение нужное и содержимое непусто
zip проходит, если содержит непустой исходник и маркер того же языка
причина записывается в Details
Это сделано потому, что так безопаснее, ведь сервис не запускает любой код и не зависит от установленных программ ит пакетов
```

### Изменённые файлы и результаты

- Создан `README.md` с архитектурой и явным разделением Store / Analyze / Gateway, end-to-end user flow и последовательностями HTTP-вызовов.
- Описаны последствия недоступности Store и Analyze, статусы 400/404/502/503, отсутствие распределённой транзакции и безопасное HTML-кодирование dashboard.
- Зафиксирована выбранная пользователем структурная эвристика: поддерживаемый непустой одиночный файл либо ZIP с непустым исходником и marker того же языка; причина записывается в `Details`; компиляторы не запускаются из соображений безопасности и независимости от toolchain.
- Добавлены таблица marker/команд, маршруты gateway, Docker/local запуск, curl-пример, команды проверки, конфигурационные ключи и ограничения.

- Раздел об ИИ ссылается на `AI_REPORT.md`, оставляет авторство архитектуры пользователю, указывает `KPO_CS_PROGRAMMER` (`@kpocsprogrammer`), модель `gpt-5.6-sol`, провайдер `openai-codex`, будущую папку `skills` с кастомным `csprog` и будущий `SOUL.md`.
- После документации `dotnet build VyshBuild.slnx` — успешно, 0 предупреждений и 0 ошибок; `dotnet test VyshBuild.slnx` — 80/80 пройдено; coverage на этом этапе — 94.56% строк и 90.18% ветвлений.

## Дополнение. Postman-коллекция

### Полный полученный промпт

```text
Заметил, что в требованиях также есть реализация Postman и/или Swagger. Я хочу, чтобы был реализован Postman со всеми вытекающими особенностями и договоренностями http. Добавь далее эту информацию по Postman и его использованию в README, данный промпт в AI_REPORT с результатами, тестами и возможными ограничениями
```

### Изменённые файлы и поведение

- Добавлены `postman/VyshBuild.postman_collection.json` формата Postman Collection 2.1 и `postman/VyshBuild.local.postman_environment.json`.
- Коллекция работает только с публичным ApiGateway и содержит health, OpenAPI, успешную/ошибочную сдачу, отчёт по id, список по заданию, скачивание артефакта, 404-сценарии, dashboard и ручную проверку 503.
- Успешная сдача сохраняет `artifactId` и `reportId` в collection variables; последующие запросы используют их автоматически. `baseUrl`, имя, задание, путь к файлу и флаг outage находятся в environment.
- Для multipart явно зафиксировано: `Content-Type` вручную не задаётся, чтобы Postman сам добавил boundary. Авторизация — `No Auth`. Описан договор 400/404/502/503.
- Добавлен `PostmanArtifactsTests`: валидность JSON, наличие всех внешних маршрутов, chaining-скриптов, HTTP-статусов и переносимых environment-переменных без password/token.
- В `README.md` добавлены импорт, выбор environment, настройка файла, порядок папок, Newman-команда, ручной outage-сценарий и ограничения локального пути.

### Тесты и результаты

- TDD RED: 2/2 focused tests сначала завершились `DirectoryNotFoundException`, потому что Postman-файлы отсутствовали. После создания коллекции и environment 2/2 прошли.
- Первый Newman run получил `ECONNREFUSED`, поскольку Docker-контейнеры к этому моменту были остановлены. После `docker compose up -d` коллекция выполнена повторно успешно.
- Newman 6.2.3: 10 запросов, 10 test scripts, 18 assertions, 0 failed; проверены папки 1–5. Ручная outage-папка намеренно не входит в обычный автоматический run.

### Ограничения

- `submissionFile` является локальным абсолютным путём и не переносится между компьютерами. После импорта Postman может потребовать выбрать файл вручную и разрешить доступ к его каталогу.
- Проверка 503 запускается отдельно после остановки зависимости с `outageExpected=true`. Договор 502 с битым downstream JSON проверяется .NET-тестами, потому что штатные контейнеры не должны генерировать некорректный JSON.

## Дополнение. Web-интерфейс

### Полный полученный промпт

```text
Теперь требуется создать простой и удобный web-интерфейс для пользователя
Через него студент должен выбрать файл, указать имя и задание, отправить работу и увидеть результат проверки. Преподаватель должен открыть отчёты по заданию и увидеть зелёные и красные карточки
Интерфейс должен работать только через ApiGateway и использовать существующие api. бизнес-логику и хранение в него не переноси, также не добавляй frrontend-фремворк (просто html + css + js внутри гейтвея)
Добавь тесты базового сценария, ошибок формы и прочих граничных случаев
Код существующих сервисов не менять
```

### Архитектурное указание

Добавить статические HTML/CSS/JS только в `ApiGateway`. Интерфейс вызывает существующий `POST /api/submissions` и открывает существующий dashboard; предметная логика, анализ и хранение остаются в прежних сервисах.

### Изменённые файлы и результаты

- В `ApiGateway/wwwroot` добавлены `index.html`, `styles.css`, `app.js`. Главная страница содержит форму сдачи и переход к преподавательскому dashboard.
- Студент вводит имя и задание, выбирает поддерживаемый исходник или ZIP, отправляет его в существующий `POST /api/submissions` и видит Accepted/Rejected, `Details`, Artifact ID, Report ID и ссылку на скачивание.
- Преподаватель вводит `assignmentId` и переходит на существующий `/api/assignments/{assignmentId}/dashboard` с зелёными и красными карточками.
- JavaScript выполняет только UI-валидацию и вызовы существующего gateway API. Данные результата выводятся через `textContent`; бизнес-логика, анализ и хранение не переносились. Frontend-фреймворки и внешние зависимости не добавлялись.
- `ApiGateway/Program.cs` дополнен только `UseDefaultFiles` и `UseStaticFiles`. FileStorageService и BuildService не изменялись.
- Добавлен `WebInterfaceTests`: корневая HTML-страница, обязательные поля, accept/20 МБ, доступный `aria-live`, существующие API-маршруты в JS, отсутствие React/Vue, доступность CSS/JS.
- TDD RED: 3/3 focused tests сначала получили 404 для `/`, `/app.js`, `/styles.css`; после реализации 3/3 прошли.
- README повторно актуализирован: добавлены web-интерфейс на `/`, браузерный user flow студента и переход преподавателя к dashboard; Postman-раздел сохранён.
- Итоговые проверки после Postman и UI: `dotnet build VyshBuild.slnx` — 0 ошибок и 0 предупреждений; `dotnet test VyshBuild.slnx` — 85/85; coverage всего production-кода — `94.57%` строк (732/774) и `90.18%` ветвлений (147/163).
- Docker-контейнеры запущены. Проверено с хоста: `/` — 200 `text/html`, `/styles.css` — 200, `/app.js` — 200. Интерфейс доступен на `http://localhost:8080/`.
