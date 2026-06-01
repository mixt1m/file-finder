using Microsoft.Extensions.Configuration;
using Npgsql;
using FileFinderHttpServer.Core;
using FileFinderHttpServer.Middleware;
using FileFinderHttpServer.Data;
using FileFinderHttpServer.Repositories;
using FileFinderHttpServer.Services;
using FileFinderHttpServer.Services.Indexing;
using FileFinderHttpServer.Services.Google;
using FileFinderHttpServer.Services.Storage;
using FileFinderHttpServer.Services.TextExtraction;
using FileFinderHttpServer.Options;
using FileFinderHttpServer.Validation;
using FileFinderHttpServer.Helpers;

var configuration = new ConfigurationBuilder()
    .AddJsonFile("appsettings.json", optional: false, reloadOnChange: true)
    .Build();

var services = new ServiceCollection();

services.AddSingleton<IConfiguration>(configuration);
var googleOptions = configuration.GetSection(GoogleOptions.SectionName).Get<GoogleOptions>() ?? new GoogleOptions();
services.AddSingleton(googleOptions);
var emailOptions = configuration.GetSection(EmailOptions.SectionName).Get<EmailOptions>() ?? new EmailOptions();
services.AddSingleton(emailOptions);

services.AddSingleton<RouteTable>();
services.AddSingleton<ErrorHandlingMiddleware>();
services.AddSingleton<SessionMiddleware>();
services.AddSingleton<AuthMiddleware>();
services.AddSingleton<ValidationMiddleware>();
services.AddSingleton<RoutingMiddleware>();
services.AddSingleton(new StaticFileMiddleware(Path.Combine(AppContext.BaseDirectory, configuration["StaticFiles"]!)));
services.AddSingleton<ExecutionMiddleware>();


var dataSourceBuilder = new NpgsqlDataSourceBuilder(configuration["Database:ConnectionString"]!);
var dataSource = dataSourceBuilder.Build();
services.AddSingleton(dataSource);


services.AddTransient<UsersRepository>();
services.AddTransient<AuthService>();
services.AddTransient<FileRecordsRepository>();
services.AddSingleton<FileStorageService>();
services.AddSingleton<IFileIndexService, LuceneFileIndexService>();
services.AddSingleton<ExtractorFactory>();
services.AddSingleton<UserIndexSnapshotService>();
services.AddTransient<SearchHistoryRepository>();
services.AddTransient<FileEventsRepository>();
services.AddTransient<FileService>();
services.AddSingleton<GoogleOAuthService>();
services.AddSingleton<GoogleDriveServiceFactory>();
services.AddSingleton<DriveStorageService>();
services.AddSingleton<EmailService>();


services.RegisterValidators();
services.AddControllers();

var maxConcurrentRequests = configuration.GetValue<int>("CountOfProcess") * Environment.ProcessorCount;
var sp = services.BuildServiceProvider();
sp.UseControllers();

var pipeline = new MiddlewarePipeline()
    .Use<ErrorHandlingMiddleware>(sp)
    .Use<SessionMiddleware>(sp)
    .Use<AuthMiddleware>(sp)
    .Use<ValidationMiddleware>(sp)
    .Use<RoutingMiddleware>(sp)
    .Use<ExecutionMiddleware>(sp)
    .Use<StaticFileMiddleware>(sp);

var server = new HttpServer(configuration["Host"]!, pipeline, sp, maxConcurrentRequests);
var cts = new CancellationTokenSource();
await server.StartAsync(cts);
