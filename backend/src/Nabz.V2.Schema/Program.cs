/*
 File: backend/src/Nabz.V2.Schema/Program.cs
 Description: Offline initial DDL generator; never opens a database connection
 Parent Dependencies: Nabz.Database.EF.Sql
*/
using Microsoft.EntityFrameworkCore;
using Nabz.Database.EF.Sql.V2;

var options = new DbContextOptionsBuilder<V2DbContext>().UseSqlServer("Server=offline;Database=OnlyForSqlGeneration;Integrated Security=true;Encrypt=true;").Options;
using var db = new V2DbContext(options);
Console.Write(db.Database.GenerateCreateScript());
