The architecture used Layer architecture MVC:  
Browser -> Controller -> Service (interface) -> NorthBankDbContext -> SQL Server

- Controllers: thin. Read the form, call a service, return a view.
- Services: the business logic.
- DTOs: data from and to forms. Models: one class per SQL table.
- Login: see [[002-cookie-auth]]