"""Generate a SQL Server import script from the four supplied workbooks."""
import argparse
import base64
from contextlib import closing
from datetime import datetime, timedelta
import hashlib
import os
from pathlib import Path
import re

from openpyxl import load_workbook

ROOT = Path(__file__).resolve().parents[1]
SOURCE = ROOT / "Сессия 1" / "импорт"
ITERATIONS = 600_000


def rows(pattern):
    path, = SOURCE.rglob(pattern)
    with closing(load_workbook(path, read_only=True, data_only=True)) as workbook:
        for row in workbook.active.iter_rows(min_row=2, values_only=True):
            if any(value is not None for value in row):
                yield row


def password_fields(password):
    salt = os.urandom(16)
    digest = hashlib.pbkdf2_hmac("sha256", password.encode(), salt, ITERATIONS)
    return tuple(base64.b64encode(value).decode("ascii") for value in (digest, salt))


def sql_value(value):
    if value is None:
        return "NULL"
    if isinstance(value, int):
        return str(int(value))
    return "N'" + value.replace("'", "''") + "'"


def insert(statements, table, *values):
    literals = ", ".join(map(sql_value, values))
    statements.append(f"INSERT INTO dbo.{table} VALUES ({literals});")


def import_records(statements):
    roles = {"Продавец": 1, "Старший смены": 2, "Администратор": 3}
    photos = {path.stem: path.name for path in (SOURCE / "Сотрудники_import").glob("*.jp*g")}
    for key, role, name, login, password, last_login, outcome in rows("Сотрудники*.xlsx"):
        employee_id = int(key.removeprefix("ID "))
        login = login.strip().lower()
        insert(statements, "employees", employee_id, roles[role], name.strip(), login,
               *password_fields(password), photos.get(name.split()[0]))
        timestamp = datetime.strptime(last_login, "%d:%m:%Y %H:%M:%S")
        insert(statements, "login_attempts (employee_id, entered_login, attempted_at, succeeded)",
               employee_id, login, moscow_to_utc(timestamp), outcome == "Успешно")

    for name, code, passport, birth, address, email, _password in rows("Клиенты*.xlsx"):
        series, number = re.fullmatch(r"Серия (\d{4}) Номер (\d{6})", passport).groups()
        insert(statements, "clients", code, name.strip(), email.strip(), address.strip(),
               birth.date().isoformat(), series, number, None)

    service_ids = set()
    for key, name, code, price in rows("Услуги*.xlsx"):
        insert(statements, "services", key, code, name, price * 100)
        service_ids.add(key)

    missing_services = set()
    statements.append("SET IDENTITY_INSERT dbo.orders ON;")
    for key, code, date, time, client, services, status, closed, duration in rows("Заказы*.xlsx"):
        amount, unit = duration.split()
        minutes = int(amount) * (1 if unit.startswith("минут") else 60)
        insert(statements, "orders (id, client_code, employee_id, source_code, created_at, duration_minutes, status, closed_at)",
               key, client, None, code, moscow_to_utc(datetime.combine(date, time)),
               minutes, status, closed.date().isoformat() if closed else None)
        for line, service in enumerate(services.split(","), start=1):
            service_id = int(service)
            if service_id not in service_ids and service_id not in missing_services:
                insert(statements, "services (id)", service_id)
                missing_services.add(service_id)
            insert(statements, "order_items", key, line, service_id, None)
    statements.append("SET IDENTITY_INSERT dbo.orders OFF;")
    return sorted(missing_services)


def moscow_to_utc(value):
    return (value - timedelta(hours=3)).isoformat(timespec="seconds") + "+00:00"


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("output", type=Path, help="Path to a new SQL Server import script")
    destination = parser.parse_args().output
    statements = ["USE ResortForestPark;", "GO", "", "SET XACT_ABORT ON;", "BEGIN TRANSACTION;"]
    missing = import_records(statements)
    statements += ["COMMIT;", "GO", ""]
    with destination.open("x", encoding="utf-8-sig") as script:
        script.write("\n".join(statements))
    print(f"Import script: {destination}")
    print(f"Service IDs missing from the catalog ({len(missing)}): {', '.join(map(str, missing))}")


if __name__ == "__main__":
    main()
