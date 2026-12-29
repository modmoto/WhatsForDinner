FROM mcr.microsoft.com/dotnet/aspnet:11.0 AS base
WORKDIR /app
EXPOSE 80

FROM mcr.microsoft.com/dotnet/sdk:11.0 AS build
WORKDIR /src
COPY ["src/WhatsForDinner.Adapters.Aldi/WhatsForDinner.Adapters.Aldi.csproj", "src/WhatsForDinner.Adapters.Aldi/"]
COPY ["src/WhatsForDinner.Adapters.Edeka/WhatsForDinner.Adapters.Edeka.csproj", "src/WhatsForDinner.Adapters.Edeka/"]
COPY ["src/WhatsForDinner.Adapters.Files/WhatsForDinner.Adapters.Files.csproj", "src/WhatsForDinner.Adapters.Files/"]
COPY ["src/WhatsForDinner.Adapters.HelloFresh/WhatsForDinner.Adapters.HelloFresh.csproj", "src/WhatsForDinner.Adapters.HelloFresh/"]
COPY ["src/WhatsForDinner.Adapters.Ingredients/WhatsForDinner.Adapters.Ingredients.csproj", "src/WhatsForDinner.Adapters.Ingredients/"]
COPY ["src/WhatsForDinner.Adapters.Mongo/WhatsForDinner.Adapters.Mongo.csproj", "src/WhatsForDinner.Adapters.Mongo/"]
COPY ["src/WhatsForDinner.Adapters.Pdf/WhatsForDinner.Adapters.Pdf.csproj", "src/WhatsForDinner.Adapters.Pdf/"]
COPY ["src/WhatsForDinner.Adapters.Rest/WhatsForDinner.Adapters.Rest.csproj", "src/WhatsForDinner.Adapters.Rest/"]
COPY ["src/WhatsForDinner.Adapters.Rewe/WhatsForDinner.Adapters.Rewe.csproj", "src/WhatsForDinner.Adapters.Rewe/"]
COPY ["src/WhatsForDinner.Adapters.Sync/WhatsForDinner.Adapters.Sync.csproj", "src/WhatsForDinner.Adapters.Sync/"]
COPY ["src/WhatsForDinner.Adapters.WebPush/WhatsForDinner.Adapters.WebPush.csproj", "src/WhatsForDinner.Adapters.WebPush/"]
COPY ["src/WhatsForDinner.Application/WhatsForDinner.Application.csproj", "src/WhatsForDinner.Application/"]
COPY ["src/WhatsForDinner.Contracts/WhatsForDinner.Contracts.csproj", "src/WhatsForDinner.Contracts/"]
COPY ["src/WhatsForDinner.Domain/WhatsForDinner.Domain.csproj", "src/WhatsForDinner.Domain/"]
COPY ["src/WhatsForDinner.Web/WhatsForDinner.Web.csproj", "src/WhatsForDinner.Web/"]
RUN dotnet restore "src/WhatsForDinner.Adapters.Rest/WhatsForDinner.Adapters.Rest.csproj"
RUN dotnet restore "src/WhatsForDinner.Adapters.Sync/WhatsForDinner.Adapters.Sync.csproj"
COPY . .

FROM build AS publish
RUN dotnet publish "src/WhatsForDinner.Adapters.Rest/WhatsForDinner.Adapters.Rest.csproj" -c Release -o /app/publish/rest
RUN dotnet publish "src/WhatsForDinner.Adapters.Sync/WhatsForDinner.Adapters.Sync.csproj" -c Release -o /app/publish/sync

FROM base AS final
WORKDIR /app
COPY --from=publish /app/publish .
# app (API + Blazor WASM)
ENV ASPNETCORE_HTTP_PORTS=80
# recipe pictures and PDFs; a new volume mounted here takes over the owner
ENV Files__Path=/data/files
RUN mkdir -p /data/files && chown $APP_UID /data/files
USER $APP_UID
# the sync runs in its own container of this image (deploy/home)
WORKDIR /app/rest
ENTRYPOINT ["dotnet", "WhatsForDinner.Adapters.Rest.dll"]
