**Librería para utilizar Entity Framework para el acceso a datos**

[![Build Status](https://github.com/kitpymes/kitpymes-core-entityframework/actions/workflows/ci.yml/badge.svg)](https://github.com/kitpymes/kitpymes-core-entityframework/actions/workflows/ci.yml) [![NuGet Status](https://img.shields.io/nuget/v/Kitpymes.Core.EntityFramework)](https://www.nuget.org/packages/Kitpymes.Core.EntityFramework/) [![NuGet Download](https://img.shields.io/nuget/dt/Kitpymes.Core.EntityFramework)](https://www.nuget.org/stats/packages/Kitpymes.Core.EntityFramework?groupby=Version) [![License: MIT](https://img.shields.io/badge/License-MIT-blue.svg)](https://github.com/kitpymes/kitpymes-core-entityframework/blob/master/docs/LICENSE.txt) [![Last Commit](https://img.shields.io/github/last-commit/kitpymes/kitpymes-core-entityframework)](https://github.com/kitpymes/kitpymes-core-entityframework/) 

## 📋 Requerimientos 

* Visual Studio 2026 o superior

* NET TargetFramework = net10.0

* SDK de .NET = 10.0.x

* C# = 12

* Conocimientos sobre Inyección de Dependencias


## 🔧 Instalación 

_Se puede instalar usando el administrador de paquetes Nuget o CLI dotnet._

_Nuget_

```
Install-Package Kitpymes.Core.EntityFramework
```

_CLI dotnet_

```
dotnet add package Kitpymes.Core.EntityFramework
```

## ⚠️ Al subir a la 3.0.0 

Un contexto cuyas entidades levantan eventos de dominio tiene que sobrescribir `PublishDomainEventAsync`, y uno con entidades auditadas, `CurrentUserId`: si no, guardar lanza. El resto de cambios, con su antes y después, en las [notas de la versión](https://github.com/kitpymes/kitpymes-core-entityframework/blob/master/docs/RELEASE_NOTES.txt).

## 🛠️ Construido con 

* [NET Core](https://dotnet.microsoft.com/download) - Framework de trabajo
* [C#](https://docs.microsoft.com/es-es/dotnet/csharp/) - Lenguaje de programación
* [Inserción de dependencias](https://docs.microsoft.com/es-es/aspnet/core/fundamentals/dependency-injection?view=aspnetcore-3.0) - Patrón de diseño de software
* [MSTest](https://docs.microsoft.com/es-es/dotnet/core/testing/unit-testing-with-mstest) - Pruebas unitarias
* [Nuget](https://www.nuget.org/) - Manejador de dependencias
* [Visual Studio](https://visualstudio.microsoft.com/) - Entorno de programacion


## ✒️ Autores 

* **Sebastian R Ferrari** - *Trabajo Inicial* - [kitpymes](https://kitpymes.com)


## 📄 Licencia 

* Este proyecto está bajo la Licencia [LICENSE](https://raw.githubusercontent.com/kitpymes/kitpymes-core-entityframework/master/docs/LICENSE.txt)


## 🎁 Gratitud 

* Este proyecto fue diseñado para compartir, creemos que es la mejor forma de ayudar 📢
* Cada persona que contribuye será invitada a tomar una 🍺 
* Gracias a todos! 🤓

---
[Kitpymes](https://github.com/kitpymes) 😊