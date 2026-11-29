# Курортный лесопарк

Настольное приложение WPF для сотрудников точки проката. Целевая платформа — Windows с .NET 8 Desktop Runtime.

## Запуск

Из корня репозитория выполните в PowerShell. Нужны Python 3.10+ с SQLite 3.37+ и .NET SDK, поддерживающий .NET 8.

```powershell
python -m pip install openpyxl==3.1.5
python database/import_data.py database/resort.sqlite
$env:RESORT_DB = (Resolve-Path 'database/resort.sqlite').Path
dotnet run --project 'Resort forest park/Resort forest park.csproj'
```

Импорт выполняется один раз для каждой базы. Для повторного импорта укажите новый путь. Тестовые учётные записи трёх ролей находятся в исходной книге «Сотрудники_import.xlsx». Для работы нескольких экземпляров на одном компьютере задайте один и тот же путь `RESORT_DB`. SQLite в этой поставке используется как общая база для процессов на одном компьютере.

На Linux доступна сборка с таргетингом Windows. Из корня репозитория с .NET SDK 10:

```bash
dotnet build 'Resort forest park.slnx' -p:EnableWindowsTargeting=true --artifacts-path /tmp/resort-build
```

## Проектирование

| Материал | Файл |
| --- | --- |
| Анализ предметной области | [Анализ](docs/domain-analysis.md) |
| ERD | [Draw.io](docs/diagrams/erd.drawio) · [PDF](docs/diagrams/erd.pdf) |
| Прецеденты | [Draw.io](docs/diagrams/use-cases.drawio) · [PDF](docs/diagrams/use-cases.pdf) |
| Физическая модель | [SQL](database/schema.sql) · [Draw.io](docs/diagrams/physical-model.drawio) · [PDF](docs/diagrams/physical-model.pdf) |
| Словарь данных | [XLSX](docs/data-dictionary.xlsx) |
| Авторизация | [Draw.io](docs/diagrams/activity-authentication.drawio) · [PDF](docs/diagrams/activity-authentication.pdf) |
| Разграничение прав | [Draw.io](docs/diagrams/activity-access.drawio) · [PDF](docs/diagrams/activity-access.pdf) |
| Капча | [Draw.io](docs/diagrams/activity-captcha.drawio) · [PDF](docs/diagrams/activity-captcha.pdf) |
| Оформление заказа | [Draw.io](docs/diagrams/activity-order.drawio) · [PDF](docs/diagrams/activity-order.pdf) |
| Каркас интерфейса | [Draw.io](docs/diagrams/wireframe.drawio) · [PDF](docs/diagrams/wireframe.pdf) |
