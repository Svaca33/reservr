using Reservr.Api.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();
builder.AddClock();
builder.AddNpgsqlDbContext<ReservrDbContext>(connectionName: "reservr");
builder.AddLiveQueries();

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    await app.MigrateDatabaseAsync();
}

app.MapDefaultEndpoints();
app.MapFeatureEndpoints();

app.Run();
