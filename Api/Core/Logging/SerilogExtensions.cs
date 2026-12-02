using Serilog;

namespace Api.Core.Logging;

public static class SerilogExtensions
{
  public static void CreateBootstrapLogger()
  {
    Log.Logger = new LoggerConfiguration()
      .MinimumLevel.Information()
      .WriteTo.Console()
      .CreateBootstrapLogger();
  }

  public static WebApplicationBuilder AddSerilogLogging(this WebApplicationBuilder builder)
  {
    builder.Host.UseSerilog((context, services, configuration) =>
    {
      string logsDirectory = Path.Combine(context.HostingEnvironment.ContentRootPath, "Logs");
      Directory.CreateDirectory(logsDirectory);

      configuration
        .ReadFrom.Configuration(context.Configuration)
        .ReadFrom.Services(services)
        .Enrich.FromLogContext()
        .WriteTo.Console()
        .WriteTo.File(
          path: Path.Combine(logsDirectory, "trabzonly-.log"),
          rollingInterval: RollingInterval.Day,
          retainedFileCountLimit: 7,
          shared: true,
          outputTemplate: "{Timestamp:yyyy-MM-dd HH:mm:ss.fff zzz} [{Level:u3}] {SourceContext}: {Message:lj}{NewLine}{Exception}");
    });

    return builder;
  }
}
