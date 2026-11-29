# Курортный лесопарк

Настольное приложение WPF для автоматизации работы пункта проката спортивного инвентаря в курортном лесопарке.

## Требования

- Windows 10/11
- .NET 8.0 Desktop Runtime
- SQL Server 2019+ (LocalDB, Express или полноценный экземпляр)

## Установка и запуск

### 1. Настройка подключения к базе данных

Перед запуском откройте файл [connection.txt](connection.txt) и измените строку подключения:

```
Server=ВАШ_СЕРВЕР;Database=ResortForestPark;Integrated Security=True;Encrypt=True;TrustServerCertificate=True;Connect Timeout=5;
```

Параметры:
- `Server` — имя вашего SQL Server (например, `localhost\SQLEXPRESS` или `DESKTOP-3QJ418U\SQLEXPRESS`)
- `Integrated Security=True` — используется аутентификация Windows
- `TrustServerCertificate=True` — для локального самоподписанного сертификата
- `TrustServerCertificate=False` — для удалённого сервера с доверенным сертификатом

### 2. Создание базы данных

Выполните скрипт [БД/Создание БД.sql](БД/Создание БД.sql) в SQL Server Management Studio или azuresql Tools. Скрипт создаст базу данных `ResortForestPark` и все необходимые таблицы.

### 3. Заполнение тестовыми данными

Выполните скрипт [БД/Заполнение данными.sql](БД/Заполнение данными.sql) для заполнения базы тестовыми данными.

### 4. Запуск приложения

```powershell
dotnet run --project 'Resort forest park/Resort forest park.csproj'
```

При сборке проекта файл `connection.txt` автоматически копируется в выходную директорию.

## Тестовые учётные записи

Для проверки приложения доступны следующие учетные записи сотрудников:

| Логин | Пароль | Роль |
|-------|--------|------|
| ivanov@namecomp.ru | ivanov123 | Администратор |
| petrov@namecomp.ru | petrov123 | Администратор |
| fedorov@namecomp.ru | fedorov123 | Сотрудник |
| mironov@namecomp.ru | mironov123 | Менеджер |
| shiryev@namecomp.ru | shiryev123 | Менеджер |
| ignatov@namecomp.ru | ignatov123 | Менеджер |
| hohlov@namecomp.ru | hohlov123 | Администратор |
| strelkov@namecomp.ru | strelkov123 | Администратор |
| belyeva@namecomp.ru | belyeva123 | Администратор |
| smirnova@namecomp.ru | smirnova123 | Администратор |

Пароли в базе хранятся в хэшированном виде. Указанные пароли — тестовые для демонстрации.

### Роли пользователей

- **Администратор** — полный доступ к системе
- **Менеджер** — управление заказами и клиентами
- **Сотрудник** — базовые операции с заказами

## Документация

| Материал | Файл |
| --- | --- |
| Анализ предметной области | [domain-analysis.md](docs/domain-analysis.md) |
| ER-диаграмма | [diagrams.drawio](docs/diagrams/diagrams.drawio) |
| ER-диаграмма (PDF) | [diagrams.pdf](docs/diagrams/diagrams.pdf) |
| Схема базы данных | [SQL](БД/Создание%20БД.sql) |
| Тестовые данные | [SQL](БД/Заполнение%20данными.sql) |
| Словарь данных | [data-dictionary.xlsx](docs/data-dictionary.xlsx) |
