FROM mcr.microsoft.com/dotnet/sdk:9.0 AS build
WORKDIR /src

COPY Pluralit.sln ./
COPY src/Pluralit.Api/Pluralit.Api.csproj src/Pluralit.Api/
RUN dotnet restore src/Pluralit.Api/Pluralit.Api.csproj

COPY src/ src/
RUN dotnet publish src/Pluralit.Api/Pluralit.Api.csproj -c Release -o /app/publish

FROM mcr.microsoft.com/dotnet/aspnet:9.0 AS runtime
WORKDIR /app

COPY --from=build /app/publish .
COPY data/ /app/data/

ENV ASPNETCORE_URLS=http://+:5000
ENV ASPNETCORE_ENVIRONMENT=Production

EXPOSE 5000

ENTRYPOINT ["dotnet", "Pluralit.Api.dll"]
