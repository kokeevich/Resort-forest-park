PRAGMA foreign_keys = ON;

CREATE TABLE roles (
    id INTEGER PRIMARY KEY,
    name TEXT NOT NULL UNIQUE
) STRICT;

INSERT INTO roles VALUES (1, 'Продавец'), (2, 'Старший смены'), (3, 'Администратор');

CREATE TABLE employees (
    id INTEGER PRIMARY KEY,
    role_id INTEGER NOT NULL REFERENCES roles(id),
    full_name TEXT NOT NULL,
    login TEXT NOT NULL UNIQUE,
    password_hash TEXT NOT NULL,
    password_salt TEXT NOT NULL,
    photo TEXT
) STRICT;

CREATE TABLE login_attempts (
    id INTEGER PRIMARY KEY,
    employee_id INTEGER REFERENCES employees(id),
    entered_login TEXT NOT NULL,
    attempted_at TEXT NOT NULL,
    succeeded INTEGER NOT NULL CHECK (succeeded IN (0, 1))
) STRICT;
CREATE INDEX login_attempts_date ON login_attempts(attempted_at);
CREATE INDEX login_attempts_login ON login_attempts(entered_login, attempted_at);

CREATE TABLE login_gate (
    workstation TEXT PRIMARY KEY,
    failures INTEGER NOT NULL CHECK (failures >= 0),
    blocked_until TEXT
) STRICT;

CREATE TABLE clients (
    code INTEGER PRIMARY KEY CHECK (code > 0),
    full_name TEXT NOT NULL,
    email TEXT NOT NULL,
    address TEXT NOT NULL,
    birth_date TEXT NOT NULL,
    passport_series TEXT NOT NULL CHECK (passport_series GLOB '[0-9][0-9][0-9][0-9]'),
    passport_number TEXT NOT NULL CHECK (passport_number GLOB '[0-9][0-9][0-9][0-9][0-9][0-9]'),
    phone TEXT
) STRICT;

CREATE TABLE services (
    id INTEGER PRIMARY KEY,
    code TEXT UNIQUE,
    name TEXT,
    hourly_kopecks INTEGER,
    CHECK (
        (code IS NULL AND name IS NULL AND hourly_kopecks IS NULL) OR
        (code IS NOT NULL AND name IS NOT NULL AND hourly_kopecks IS NOT NULL AND hourly_kopecks >= 0)
    )
) STRICT;

CREATE TABLE orders (
    id INTEGER PRIMARY KEY,
    client_code INTEGER NOT NULL REFERENCES clients(code),
    employee_id INTEGER REFERENCES employees(id),
    source_code TEXT,
    created_at TEXT NOT NULL,
    duration_minutes INTEGER NOT NULL CHECK (duration_minutes > 0),
    status TEXT NOT NULL CHECK (status IN ('Новая', 'В прокате', 'Закрыта')),
    closed_at TEXT
) STRICT;

CREATE TABLE order_items (
    order_id INTEGER NOT NULL REFERENCES orders(id),
    line_number INTEGER NOT NULL CHECK (line_number > 0),
    service_id INTEGER NOT NULL REFERENCES services(id),
    charged_hourly_kopecks INTEGER CHECK (charged_hourly_kopecks >= 0),
    PRIMARY KEY (order_id, line_number)
) STRICT;
