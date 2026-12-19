using Reservr.Api.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();
builder.AddClock();
builder.AddNpgsqlDbContext<ReservrDbContext>(connectionName: "reservr");
builder.AddLiveQueries();
UnhandledExceptionHandler.AddUnhandledExceptionHandling(builder.Services);

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    await app.MigrateDatabaseAsync();
}

app.UseExceptionHandler(_ => { });

app.MapDefaultEndpoints();
app.MapFeatureEndpoints();

app.Run();
