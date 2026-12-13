@echo off
rem Creates the DawraMarketplace database on a local SQL Server and loads it, in order:
rem   1. database\01_schema.sql       (database, tables, procedures, functions, views)
rem   2. database\02_seed_data.sql    (sample data)
rem   3. database\03_web_helpers.sql  (read helpers used by the pages)
rem Usage:  setup-windows.cmd                 -> uses localhost\SQLEXPRESS
rem         setup-windows.cmd localhost       -> default instance
rem         setup-windows.cmd "(localdb)\MSSQLLocalDB"
rem Add  reset  as a 2nd argument to drop and rebuild the database.
setlocal
cd /d "%~dp0"
set "SERVER=%~1"
if "%SERVER%"=="" set "SERVER=localhost\SQLEXPRESS"
set "DB=DawraMarketplace"
where sqlcmd >nul 2>nul || (echo sqlcmd not found. Install the SQL Server command line tools, or run the 3 files in SSMS in the order above. & exit /b 1)
set "SQL=sqlcmd -S "%SERVER%" -E -C -b"

if /i "%~2"=="reset" %SQL% -Q "IF DB_ID('%DB%') IS NOT NULL BEGIN ALTER DATABASE %DB% SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE %DB%; END" || exit /b 1

echo [1/3] 01_schema.sql
%SQL% -i database\01_schema.sql >nul || (echo Failed. If the database already exists, run: setup-windows.cmd "%SERVER%" reset & exit /b 1)
echo [2/3] 02_seed_data.sql
%SQL% -i database\02_seed_data.sql >nul || exit /b 1
echo [3/3] 03_web_helpers.sql
%SQL% -i database\03_web_helpers.sql >nul || exit /b 1
echo Done. Admin login: mona.hassan / Pass@001
