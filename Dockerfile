FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build

WORKDIR /src
COPY . .

RUN dotnet restore src/Helpdesk.Api/Helpdesk.Api.csproj
RUN dotnet restore src/Helpdesk.Web/Helpdesk.Web.csproj

RUN dotnet publish src/Helpdesk.Api/Helpdesk.Api.csproj -c Release -o /out/api --no-restore
RUN dotnet publish src/Helpdesk.Web/Helpdesk.Web.csproj -c Release -o /out/web --no-restore

# The API serves the Blazor application on the same origin. A relative base URL
# avoids baking the generated Render hostname into the image.
RUN printf '{\n  "ApiBaseUrl": "/"\n}\n' > /out/web/wwwroot/appsettings.json

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime

WORKDIR /app
COPY --from=build /out/api .
COPY --from=build /out/web/wwwroot ./wwwroot

ENV ASPNETCORE_ENVIRONMENT=Production
EXPOSE 10000

CMD ["sh", "-c", "dotnet Helpdesk.Api.dll --urls http://0.0.0.0:${PORT:-10000}"]
