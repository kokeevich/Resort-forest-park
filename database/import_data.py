"""Create a new rental database from the four supplied workbooks."""
import argparse
import base64
from contextlib import closing
from datetime import datetime, timedelta
import hashlib
import os
from pathlib import Path
import re
import sqlite3
import tempfile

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


def import_records(db):
    roles = {name: key for key, name in db.execute("SELECT id, name FROM roles")}
    photos = {path.stem: path.name for path in (SOURCE / "Сотрудники_import").glob("*.jp*g")}
    for key, role, name, login, password, last_login, outcome in rows("Сотрудники*.xlsx"):
        employee_id = int(key.removeprefix("ID "))
        login = login.strip().lower()
        db.execute(
            "INSERT INTO employees VALUES (?, ?, ?, ?, ?, ?, ?)",
            (employee_id, roles[role], name.strip(), login,
             *password_fields(password), photos.get(name.split()[0])),
        )
        timestamp = datetime.strptime(last_login, "%d:%m:%Y %H:%M:%S")
        db.execute(
            "INSERT INTO login_attempts(employee_id, entered_login, attempted_at, succeeded) VALUES (?, ?, ?, ?)",
            (employee_id, login, moscow_to_utc(timestamp), outcome == "Успешно"),
        )

    for name, code, passport, birth, address, email, _password in rows("Клиенты*.xlsx"):
        series, number = re.fullmatch(r"Серия (\d{4}) Номер (\d{6})", passport).groups()
        db.execute(
            "INSERT INTO clients VALUES (?, ?, ?, ?, ?, ?, ?, NULL)",
            (code, name.strip(), email.strip(), address.strip(), birth.date().isoformat(), series, number),
        )

    service_ids = set()
    for key, name, code, price in rows("Услуги*.xlsx"):
        db.execute("INSERT INTO services VALUES (?, ?, ?, ?)", (key, code, name, price * 100))
        service_ids.add(key)

    missing_services = set()
    for key, code, date, time, client, services, status, closed, duration in rows("Заказы*.xlsx"):
        amount, unit = duration.split()
        minutes = int(amount) * (1 if unit.startswith("минут") else 60)
        db.execute(
            "INSERT INTO orders VALUES (?, ?, NULL, ?, ?, ?, ?, ?)",
            (key, client, code, moscow_to_utc(datetime.combine(date, time)), minutes,
             status, closed.date().isoformat() if closed else None),
        )
        for line, service in enumerate(services.split(","), start=1):
            service_id = int(service)
            if service_id not in service_ids and service_id not in missing_services:
                db.execute("INSERT INTO services(id) VALUES (?)", (service_id,))
                missing_services.add(service_id)
            db.execute("INSERT INTO order_items VALUES (?, ?, ?, NULL)", (key, line, service_id))
    return sorted(missing_services)


def moscow_to_utc(value):
    return (value - timedelta(hours=3)).isoformat(timespec="seconds") + "Z"


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("database", type=Path, help="Path to a new SQLite database")
    destination = parser.parse_args().database.resolve()
    destination.parent.mkdir(parents=True, exist_ok=True)
    with tempfile.TemporaryDirectory(dir=destination.parent) as temp:
        source = Path(temp) / "import.sqlite"
        with closing(sqlite3.connect(source)) as db:
            db.executescript((ROOT / "database" / "schema.sql").read_text(encoding="utf-8"))
            with db:
                missing = import_records(db)
                if db.execute("PRAGMA foreign_key_check").fetchone():
                    raise ValueError("Foreign key check failed")
            for table in ("employees", "login_attempts", "clients", "orders", "order_items"):
                count, = db.execute(f"SELECT COUNT(*) FROM {table}").fetchone()
                print(f"{table}: {count}")
        source.chmod(0o600)
        os.link(source, destination)
    print(f"Service IDs missing from the catalog ({len(missing)}): {', '.join(map(str, missing))}")


if __name__ == "__main__":
    main()
