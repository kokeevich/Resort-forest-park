# Курортный лесопарк

Настольное приложение WPF для сотрудников точки проката. Целевая платформа — Windows с .NET 8 Desktop Runtime.

## Запуск

1. Откройте [database/schema.sql](database/schema.sql) в SQL Server Management Studio и выполните на своём экземпляре SQL Server. Скрипт создаёт базу `ResortForestPark`, таблицы и роли. Выполните его один раз. Учётной записи для установки нужно право создания базы.
2. В [connection.txt](connection.txt) указан экземпляр `DESKTOP-3QJ418U\SQLEXPRESS`. Приложение подключается от текущей учётной записи Windows. Она должна иметь доступ на чтение и запись в `ResortForestPark`.
3. Выполните [database/seed.sql](database/seed.sql) в SSMS, чтобы заполнить созданные таблицы всеми данными из [import.xlsx](database/import.xlsx). Скрипт рассчитан на первичное заполнение базы. При ручном импорте Excel используйте его вместо SQL-скрипта: загружайте листы в порядке книги, пропустите `roles`, `login_gate` и «Примечания», включите сохранение IDENTITY для `login_attempts` и `orders` и импортируйте паспортные поля как текст.

Запустите приложение из корня репозитория. При сборке `connection.txt` копируется рядом с исполняемым файлом. В уже собранной поставке измените файл рядом с EXE.

```powershell
dotnet run --project 'Resort forest park/Resort forest park.csproj'
```

Тестовые учётные записи для входа в приложение находятся в исходной книге «Сотрудники_import.xlsx». Для локального SQL Server настройка `TrustServerCertificate=True` позволяет использовать самоподписанный сертификат. Для удалённого сервера с доверенным сертификатом установите `TrustServerCertificate=False`.

На Linux доступна сборка с таргетингом Windows. Из корня репозитория с .NET SDK 10:

```bash
dotnet build 'Resort forest park.slnx' -p:EnableWindowsTargeting=true --artifacts-path /tmp/resort-build
```

## Проектирование

| Материал | Файл |
| --- | --- |
| Анализ предметной области | [Анализ](docs/domain-analysis.md) |
| Прецеденты, ERD и карта экранов | [Единый PDF](docs/diagrams/diagrams.pdf) · [Draw.io](docs/diagrams/diagrams.drawio) |
| Физическая модель SQL Server | [SQL](database/schema.sql) |
| Словарь данных | [XLSX](docs/data-dictionary.xlsx) |
