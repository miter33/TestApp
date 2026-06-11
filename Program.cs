using WorldCup26.Endpoints;
using WorldCup26.Services;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();
builder.Services.AddMemoryCache();
builder.Services.AddSingleton<CachedDataService>();
builder.Services.AddHttpClient<ApiFootballClient>();
builder.Services.AddHttpClient<FootballDataClient>();
builder.Services.AddHttpClient();
builder.Services.AddSingleton<NewsService>();

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseDefaultFiles();
app.UseStaticFiles();
app.MapApiEndpoints();

app.Run();
