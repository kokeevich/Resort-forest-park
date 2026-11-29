IF DB_ID(N'ResortForestPark') IS NULL
    CREATE DATABASE ResortForestPark;
GO

USE ResortForestPark;
GO

SET XACT_ABORT ON;
BEGIN TRANSACTION;

CREATE TABLE dbo.roles (
    id int PRIMARY KEY,
    name nvarchar(50) NOT NULL UNIQUE
);

INSERT INTO dbo.roles (id, name)
VALUES (1, N'Продавец'), (2, N'Старший смены'), (3, N'Администратор');

CREATE TABLE dbo.employees (
    id bigint PRIMARY KEY,
    role_id int NOT NULL REFERENCES dbo.roles(id),
    full_name nvarchar(160) NOT NULL,
    login nvarchar(100) COLLATE Latin1_General_100_BIN2 NOT NULL UNIQUE,
    password_hash varchar(44) NOT NULL,
    password_salt varchar(24) NOT NULL,
    photo nvarchar(255) NULL
);

CREATE TABLE dbo.login_attempts (
    id bigint IDENTITY(1, 1) PRIMARY KEY,
    employee_id bigint NULL REFERENCES dbo.employees(id),
    entered_login nvarchar(100) COLLATE Latin1_General_100_BIN2 NOT NULL,
    attempted_at datetimeoffset NOT NULL,
    succeeded bit NOT NULL
);

CREATE INDEX login_attempts_date ON dbo.login_attempts(attempted_at);
CREATE INDEX login_attempts_login ON dbo.login_attempts(entered_login, attempted_at);

CREATE TABLE dbo.login_gate (
    workstation nvarchar(128) PRIMARY KEY,
    failures int NOT NULL CHECK (failures >= 0),
    blocked_until datetimeoffset NULL
);

CREATE TABLE dbo.clients (
    code bigint PRIMARY KEY CHECK (code > 0),
    full_name nvarchar(160) NOT NULL,
    email nvarchar(254) NOT NULL,
    address nvarchar(250) NOT NULL,
    birth_date date NOT NULL,
    passport_series varchar(4) NOT NULL CHECK (passport_series LIKE '[0-9][0-9][0-9][0-9]'),
    passport_number varchar(6) NOT NULL CHECK (passport_number LIKE '[0-9][0-9][0-9][0-9][0-9][0-9]'),
    phone nvarchar(26) NULL
);

CREATE TABLE dbo.services (
    id bigint PRIMARY KEY,
    code nvarchar(100) NULL,
    name nvarchar(250) NULL,
    hourly_kopecks bigint NULL,
    CHECK (
        (code IS NULL AND name IS NULL AND hourly_kopecks IS NULL) OR
        (code IS NOT NULL AND name IS NOT NULL AND hourly_kopecks IS NOT NULL AND hourly_kopecks >= 0)
    )
);

CREATE UNIQUE INDEX services_code ON dbo.services(code) WHERE code IS NOT NULL;

CREATE TABLE dbo.orders (
    id bigint IDENTITY(1, 1) PRIMARY KEY,
    client_code bigint NOT NULL REFERENCES dbo.clients(code),
    employee_id bigint NULL REFERENCES dbo.employees(id),
    source_code nvarchar(100) NULL,
    created_at datetimeoffset NOT NULL,
    duration_minutes int NOT NULL CHECK (duration_minutes > 0),
    status nvarchar(20) NOT NULL CHECK (status IN (N'Новая', N'В прокате', N'Закрыта')),
    closed_at date NULL
);

CREATE TABLE dbo.order_items (
    order_id bigint NOT NULL REFERENCES dbo.orders(id),
    line_number int NOT NULL CHECK (line_number > 0),
    service_id bigint NOT NULL REFERENCES dbo.services(id),
    charged_hourly_kopecks bigint NULL CHECK (charged_hourly_kopecks >= 0),
    PRIMARY KEY (order_id, line_number)
);

COMMIT;
GO
