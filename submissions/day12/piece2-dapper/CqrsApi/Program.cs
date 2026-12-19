using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

var builder = WebApplication.CreateBuilder(args);

var connectionString = builder.Configuration.GetConnectionString("CqrsDb")
    ?? "Server=localhost;Database=QuotesDb;Trusted_Connection=True;TrustServerCertificate=True;";
var logSql = builder.Configuration.GetValue<bool>("LogSql");

builder.Services.ConfigureHttpJsonOptions(o =>
    o.SerializerOptions.Converters.Add(new System.Text.Json.Serialization.JsonStringEnumConverter()));

builder.Services.AddDbContext<CqrsDbContext>(options =>
{
    options.UseSqlServer(connectionString);
    if (logSql)
    {
        options.LogTo(
            Console.WriteLine,
            (eventId, level) => eventId.Id == RelationalEventId.CommandExecuted.Id,
            DbContextLoggerOptions.None);
    }
});

builder.Services.AddSingleton(new DbSettings(connectionString));

builder.Services.AddMediatR(cfg => cfg.RegisterServicesFromAssemblyContaining<Program>());

var app = builder.Build();

// COMMAND endpoint (write)
app.MapPost("/api/authors/{authorId:int}/quotes",
    async (int authorId, AddQuoteRequest body, IMediator mediator, CancellationToken ct) =>
    {
        var result = await mediator.Send(new AddQuoteCommand(authorId, body.Text), ct);
        return result.Status switch
        {
            AddQuoteStatus.Created => Results.Created($"/api/authors/{authorId}/summary", result),
            AddQuoteStatus.AuthorNotFound => Results.NotFound(result),
            _ => Results.BadRequest(result)
        };
    });

// QUERY endpoint (read)
app.MapGet("/api/authors/{authorId:int}/summary",
    async (int authorId, IMediator mediator, CancellationToken ct) =>
    {
        var view = await mediator.Send(new GetAuthorSummaryQuery(authorId), ct);
        return view is null ? Results.NotFound() : Results.Ok(view);
    });

// Dapper version of the same read (the correctness check compares it with /summary)
app.MapGet("/api/authors/{authorId:int}/summary-dapper",
    async (int authorId, bool? tuned, IMediator mediator, CancellationToken ct) =>
    {
        var view = await mediator.Send(new GetAuthorSummaryDapperQuery(authorId, tuned ?? false), ct);
        return view is null ? Results.NotFound() : Results.Ok(view);
    });

app.Run();

public record AddQuoteRequest(string Text);