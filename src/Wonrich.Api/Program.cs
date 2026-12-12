using MccIntakeService;
using ProcessingService;
using QualityLab.Api;
using TraceabilityService;
using Wonrich.Api;
using Wonrich.AuthService;

var builder = WebApplication.CreateBuilder(args);

// All five modules, unless Modules:Enabled names some: each module's tests start only their own.
var modules = ModuleSelection.From(
    builder.Configuration,
    [AuthModule.Name, MccIntakeModule.Name, ProcessingModule.Name, QualityLabModule.Name, TraceabilityModule.Name]);

// The host's own services first: they clear the controller list that the modules then fill.
builder.AddWonrichApi();

if (modules.Includes(AuthModule.Name)) builder.AddAuthModule();
if (modules.Includes(MccIntakeModule.Name)) builder.AddMccIntakeModule();
if (modules.Includes(ProcessingModule.Name)) builder.AddProcessingModule();
if (modules.Includes(QualityLabModule.Name)) builder.AddQualityLabModule();
if (modules.Includes(TraceabilityModule.Name)) builder.AddTraceabilityModule();

var app = builder.Build();

modules.LogSelection(app.Logger);

app.UseWonrichApi();

// Migrations (and Auth's starter accounts) outside Production; see each module's Map method.
if (modules.Includes(AuthModule.Name)) await app.MapAuthModuleAsync();
if (modules.Includes(MccIntakeModule.Name)) app.MapMccIntakeModule();
if (modules.Includes(ProcessingModule.Name)) app.MapProcessingModule();
if (modules.Includes(QualityLabModule.Name)) app.MapQualityLabModule();
if (modules.Includes(TraceabilityModule.Name)) app.MapTraceabilityModule();

app.MapWonrichApi();

app.Run();

/// <summary>Exposed so the tests can host the application through WebApplicationFactory.</summary>
public partial class Program;
