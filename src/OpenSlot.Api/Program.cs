using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using OpenSlot.Api.Api;
using OpenSlot.Api.Engine;
using OpenSlot.Api.Data;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddDbContext<OpenSlotDbContext>(o =>
    o.UseSqlServer(builder.Configuration.GetConnectionString("OpenSlot")));
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddScoped<BookingEngine>();

builder.Services.ConfigureHttpJsonOptions(o =>
    o.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(o => o.SwaggerDoc("v1", new() { Title = "OpenSlot API", Version = "v1" }));

// Widget'ın başka sitelere gömülebilmesi için CORS (üretimde izinli alan adları ayarlanmalı).
builder.Services.AddCors(o => o.AddDefaultPolicy(p => p.AllowAnyOrigin().AllowAnyHeader().AllowAnyMethod()));

var app = builder.Build();

app.UseSwagger();
app.UseSwaggerUI();
app.UseCors();

// Veritabanını oluştur (migration'lar) ve istenirse demo veriyi yükle.
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<OpenSlotDbContext>();
    await db.Database.MigrateAsync();
    if (app.Configuration.GetValue<bool>("Demo:Seed"))
        await DemoSeeder.SeedAsync(db);
}

app.MapGet("/", () => Results.Redirect("/swagger"));
app.MapOpenSlot();

app.Run();
