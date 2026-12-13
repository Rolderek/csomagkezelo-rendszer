# Grand Package Delivery

ASP.NET Core Web API backend (.NET 10), React + Vite frontend.

## Szükséges eszközök

- .NET 10 SDK, vagy Visual Studio webes fejlesztési eszközökkel.
- SQL Server Express LocalDB (`MSSQLLocalDB`).
- Node.js 24 és npm.

## Backend

A projekt gyökeréből:

```powershell
dotnet tool restore
dotnet ef database update --project backend/Csomagkuldo
dotnet run --project backend/Csomagkuldo --launch-profile https
```

Visual Studióban nyisd meg a `backend/Csomagkuldo/Csomagkuldo.slnx` fájlt.
A kezdőprojekt legyen `Csomagkuldo`. A Package Manager Console-ban a
`Csomagkuldo` projektet kiválasztva futtasd az `Update-Database` parancsot,
majd indítsd a **https** profilt.

API: `https://localhost:7259/api`.
OpenAPI: `https://localhost:7259/openapi/v1.json`.
Tanúsítványhiba esetén: `dotnet dev-certs https --trust`.

## Frontend

Másik terminálban, a projekt gyökeréből:

```powershell
cd frontend
npm ci
npm run dev
```

Megnyitás: `http://localhost:5173`.
