/* =====================================================================
   01 · Create the Legatus database
   Run this first, in SQL Server Management Studio (SSMS) or sqlcmd.
   ===================================================================== */

IF DB_ID(N'Legatus') IS NULL
    CREATE DATABASE Legatus;
GO
