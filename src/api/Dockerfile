FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY GroceryStore.Api/GroceryStore.Api.csproj GroceryStore.Api/
RUN dotnet restore GroceryStore.Api/GroceryStore.Api.csproj
COPY GroceryStore.Api/ GroceryStore.Api/
RUN dotnet publish GroceryStore.Api/GroceryStore.Api.csproj -c Release -o /app --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
ENV ASPNETCORE_URLS=http://+:8080 \
    ASPNETCORE_ENVIRONMENT=Production
EXPOSE 8080
COPY --from=build /app .
USER $APP_UID
ENTRYPOINT ["dotnet", "GroceryStore.Api.dll"]
