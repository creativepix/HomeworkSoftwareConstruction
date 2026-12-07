# VyshBuild

VyshBuild принимает студенческую работу, сохраняет исходный файл, проверяет структуру проекта и формирует отчёт для преподавателя. Решение написано на C# и .NET 10.

## Архитектура

```text
Клиент
  |
  v
ApiGateway :8080
  |                    |
  | HTTP               | HTTP
  v                    v
FileStorageService    BuildService
  |                    |
  v                    v
файлы + metadata JSON  reports JSON
```

### Разделение ответственности

| Компонент | Ответственность |
|---|---|
| `FileStorageService` (Store) | Сохраняет файл на диске, хранит метаданные в JSON, выдаёт сведения и содержимое. Ничего не знает о студентах и проверке проекта. |
| `BuildService` (Analyze) | Проверяет одиночный файл или ZIP по структурной эвристике, создаёт и хранит `BuildReport`. Не владеет сохранёнными артефактами. |
| `ApiGateway` (Gateway) | Единственная внешняя точка входа. Проверяет запрос, проксирует чтение и через `SubmissionService` координирует сценарий `Store -> Analyze`. Сам данные не хранит. |

Основные контракты:

- `IArtifactStorage` — хранение артефактов;
- `IBuildAnalyzer` — анализ содержимого;
- `IBuildReportRepository` — хранение отчётов;
- `IFileStorageClient` и `IBuildServiceClient` — HTTP-доступ gateway к внутренним сервисам;
- `SubmissionService` — Facade полного сценария сдачи.

`Program.cs` каждого проекта является composition root: регистрирует зависимости и маршруты, но не содержит предметной логики.

## User flow

1. Студент открывает `http://localhost:8080`, вводит имя и идентификатор задания, выбирает файл.
2. Web-интерфейс отправляет файл, `studentName` и `assignmentId` в `POST /api/submissions`.
3. Gateway проверяет обязательные поля и лимит 20 МБ.
4. `SubmissionService` вызывает `FileStorageService: POST /artifacts`.
5. Store сохраняет файл и метаданные, затем возвращает `ArtifactId`.
6. Gateway передаёт тот же файл, `ArtifactId`, имя студента и задание в `BuildService: POST /reports`.
7. Analyze применяет эвристику, сохраняет `BuildReport` и возвращает результат.
8. Web-интерфейс показывает статус, причину, Artifact ID, Report ID и ссылку на скачивание.
9. Преподаватель вводит задание на главной странице и открывает dashboard: успешные работы показаны зелёным, отклонённые — красным.

Если FileStorageService (Store) недоступен, сценарий останавливается до анализа и gateway возвращает 503. Если BuildService (Analyze) недоступен после сохранения файла, gateway тоже возвращает 503, но артефакт остаётся в Store без отчёта. Распределённой транзакции и компенсирующего удаления в текущем контракте нет.

## Технические сценарии обмена

### Сдача

```text
Client -> Gateway: multipart(file, studentName, assignmentId)
Gateway -> FileStorageService: POST /artifacts
FileStorageService -> Gateway: 201 ArtifactInfo
Gateway -> BuildService: POST /reports(file, artifactId, studentName, assignmentId)
BuildService -> Gateway: 201 BuildReport
Gateway -> Client: 201 SubmissionResult
```

### Получение данных

- `GET /api/reports/{reportId}` проксируется в BuildService.
- `GET /api/assignments/{assignmentId}/reports` получает список из BuildService.
- `GET /api/artifacts/{artifactId}/content` скачивает файл из FileStorageService.
- Dashboard получает отчёты из BuildService и безопасно кодирует все пользовательские строки через `HtmlEncoder`.

### Ошибки

| Статус | Когда возвращается |
|---|---|
| 400 | Неверные данные, Guid, multipart или файл больше 20 МБ |
| 404 | Артефакт, содержимое или отчёт не найден |
| 502 | Внутренний сервис ответил ошибкой или вернул некорректный JSON |
| 503 | Внутренний сервис недоступен или превысил timeout 10 секунд |

Общий `catch (Exception)` не используется. Ожидаемые ошибки обрабатываются явно.

## Алгоритм проверки на сборку

Выбрана структурная эвристика без запуска компиляторов.

- Одиночный файл проходит, если его расширение поддерживается и содержимое непустое.
- ZIP проходит, если открывается, содержит непустой исходник и marker того же языка.
- Причина принятия или отклонения записывается в `BuildReport.Details`.

Поддерживаются `.cs`, `.java`, `.kt`, `.go`, `.py`, `.c`, `.cpp`, `.asm`.

Примеры соответствий:

| Исходник | Marker | Команда, указанная в `Details` |
|---|---|---|
| `.cs` | `.sln`, `.slnx`, `.csproj` | `dotnet build` |
| `.java` | `pom.xml`, `build.gradle` | `mvn compile / gradle build` |
| `.kt` | `build.gradle.kts`, `build.gradle`, `pom.xml` | `gradle build / mvn compile` |
| `.go` | `go.mod` | `go build ./...` |
| `.py` | `pyproject.toml`, `requirements.txt`, `setup.py` | `python -m py_compile` |
| `.c`, `.cpp` | `CMakeLists.txt`, `Makefile`, `.vcxproj` | `cmake --build / make / msbuild` |
| `.asm` | `Makefile`, `CMakeLists.txt` | `nasm / make` |

Marker обязан соответствовать языку: `Program.cs` вместе с `go.mod` не считается C#-проектом.

Эвристика выбрана пользователем. Она безопаснее настоящей сборки: сервис не запускает недоверенный код и build-скрипты, а также не зависит от установленных JDK, Maven, Gradle, Go, CMake, NASM и других toolchain-пакетов. Ограничение подхода: успешный отчёт означает «структура похожа на собираемый проект», а не гарантирует компиляцию.

## API Gateway

### Web-интерфейс

Главная страница доступна по адресу:

```text
http://localhost:8080/
```

Интерфейс написан на обычных HTML, CSS и JavaScript без frontend-фреймворка. Он находится только в ApiGateway, вызывает существующий API и не содержит бизнес-логики или хранения. Форма проверяет обязательные поля и размер файла до отправки; серверная валидация остаётся обязательной и выполняется независимо.

| Метод | Маршрут |
|---|---|
| POST | `/api/submissions` |
| GET | `/api/assignments/{assignmentId}/reports` |
| GET | `/api/reports/{reportId}` |
| GET | `/api/artifacts/{artifactId}/content` |
| GET | `/api/assignments/{assignmentId}/dashboard` |
| GET | `/health` |
| GET | `/openapi/v1.json` |

Пример сдачи:

```bash
curl -F "studentName=Иван Иванов" \
     -F "assignmentId=hw3" \
     -F "file=@solution.zip" \
     http://localhost:8080/api/submissions
```

Пример dashboard:

```text
http://localhost:8080/api/assignments/hw3/dashboard
```

## Postman

Готовые файлы находятся в каталоге `postman`:

- `VyshBuild.postman_collection.json` — коллекция публичного API Gateway;
- `VyshBuild.local.postman_environment.json` — локальное окружение для `http://localhost:8080`.

Порядок работы:

1. Запустить систему через `docker compose up --build -d`.
2. Импортировать в Postman collection и environment.
3. Выбрать окружение `VyshBuild Local`.
4. В environment заполнить `submissionFile` абсолютным путём к исходнику или ZIP. Если Postman не подставил путь в file-поле, открыть `POST /api/submissions` → Body → `file` и выбрать файл вручную.
5. Запустить папки 1–5 по порядку. После успешной сдачи тест-скрипт сохранит `artifactId` и `reportId` в collection variables, поэтому следующие запросы выполнятся без ручного копирования ID.

Коллекция содержит:

- health и OpenAPI;
- успешную и ошибочную сдачу;
- получение отчёта и списка по заданию;
- скачивание артефакта;
- 404 для отсутствующих ресурсов;
- HTML-dashboard;
- отдельный ручной сценарий 503 при остановленном внутреннем сервисе.

Для multipart не нужно вручную задавать `Content-Type`: Postman сам добавляет корректный `boundary`. Авторизация в текущем API отсутствует (`No Auth`). Договорённости по статусам: 400 — неправильный запрос, 404 — ресурс не найден, 502 — ошибочный ответ внутреннего сервиса, 503 — сервис недоступен или истёк timeout.

Проверка через Newman:

```bash
npx newman run postman/VyshBuild.postman_collection.json \
  -e postman/VyshBuild.local.postman_environment.json \
  --env-var "submissionFile=/absolute/path/to/main.py" \
  --folder "1. Service checks" \
  --folder "2. Submission flow" \
  --folder "3. Reports" \
  --folder "4. Artifacts" \
  --folder "5. Teacher dashboard"
```

Локальный путь к файлу не переносится между компьютерами и не должен содержать секреты. Postman может потребовать разрешить доступ к каталогу файла в настройках приложения.

## Запуск

Требуются .NET SDK 10 и Docker для контейнерного запуска.

### Docker Compose

```bash
docker compose up --build -d
```

Gateway доступен на `http://localhost:8080`. FileStorageService и BuildService доступны только во внутренней сети Compose.

Остановка:

```bash
docker compose down
```

Данные внутренних сервисов находятся в отдельных named volumes:

- `file_storage_data`;
- `build_reports_data`.

### Локальный запуск

В трёх терминалах:

```bash
dotnet run --project FileStorageService/FileStorageService.csproj
dotnet run --project BuildService/BuildService.csproj
dotnet run --project ApiGateway/ApiGateway.csproj
```

Адреса внутренних сервисов задаются через:

```text
Services:FileStorage
Services:Build
```

Пути хранения:

```text
Storage:RootPath
BuildReports:FilePath
```

## Проверка

```bash
dotnet build VyshBuild.slnx
dotnet test VyshBuild.slnx
dotnet test VyshBuild.slnx --collect:"XPlat Code Coverage" --settings coverage.runsettings
dotnet list VyshBuild.slnx package --vulnerable --include-transitive
```

Текущий результат: 85 тестов, 94.57% строк и 90.18% ветвлений по production-коду трёх сервисов.

## Ограничения

- Настоящие компиляторы не запускаются.
- JSON-хранилища рассчитаны на один процесс и переписывают файл целиком.
- Если Analyze недоступен после Store, сохранённый файл автоматически не удаляется.
- Retry не используется, чтобы повторная отправка не создавала неявные дубликаты.
- `/health` gateway проверяет сам gateway; доступность внутренних сервисов проверяется при запросе.
- ZIP проверяется по содержимому и marker, но защита от ZIP bomb не реализована.

## Использование ИИ

Архитектуру, разделение Store / Analyze / Gateway, Facade и алгоритм эвристики определил пользователь. ИИ не приписывается авторство этих решений.

Реализация, тесты и этот README готовились с помощью агента `KPO_CS_PROGRAMMER` (`@kpocsprogrammer`) в Hermes. Использовалась модель `gpt-5.6-sol` через провайдер `openai-codex`. Полные промпты, вклад ИИ и фактические результаты проверок записаны в [AI_REPORT.md](AI_REPORT.md).

При сдаче также будут предоставлены:

- папка `skills` со скиллами агента, включая кастомный `csprog`;
- файл `SOUL.md` с настройками роли и стиля агента.

Автор работы проверяет итоговый код и отвечает за его защиту.
