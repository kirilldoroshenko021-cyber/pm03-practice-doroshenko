# Модель данных DataLens 1.0

```mermaid
erDiagram
    ROLES ||--o{ USERS : has
    ROLES ||--o{ ROLE_PERMISSIONS : grants
    PERMISSIONS ||--o{ ROLE_PERMISSIONS : included
    USERS ||--o{ DATASETS : imports
    USERS ||--o{ DASHBOARDS : creates
    DATASETS ||--o{ DATASET_COLUMNS : contains
    DATASETS ||--o{ DATASET_ROWS : contains
    DASHBOARDS ||--o{ WIDGETS : contains
    USERS ||--o{ AUDIT_LOG : performs
    USERS ||--o{ IMPORT_RUNS : starts
    DATASETS ||--o{ IMPORT_RUNS : imported_in
```

## Таблицы

- `roles(id, code, name)` — admin, analyst, viewer.
- `permissions(code, name)` — коды прав.
- `role_permissions(role_id, permission_code)` — матрица прав.
- `users(id, username, password_hash, role_id, is_active, created_at, last_login_at)`.
- `datasets(id, name, original_file_name, rows_count, columns_count, created_by, created_at)`.
- `dataset_columns(id, dataset_id, name, data_type, ordinal)`.
- `dataset_rows(id, dataset_id, row_no, data_json)` — строки в JSON, структура колонок в `dataset_columns`.
- `dashboards(id, name, description, created_by, created_at, updated_at)`.
- `widgets(id, dashboard_id, dataset_id, title, chart_type, x_column, y_column, aggregate, filter_json, position, size)`.
- `import_runs(id, dataset_id, user_id, file_name, file_size, rows_total, rows_imported, rows_fixed, status, started_at, finished_at, report_json)`.
- `audit_log(id, user_id, action, entity_type, entity_id, details, created_at)`.

## Индексы

- `dataset_rows(dataset_id, row_no)`
- `import_runs(dataset_id, started_at)`
- `audit_log(created_at)`
- `users(username)` — уникальный