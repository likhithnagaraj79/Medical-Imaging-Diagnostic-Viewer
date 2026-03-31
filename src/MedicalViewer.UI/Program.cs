using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using MedicalViewer.Core.Interfaces;
using MedicalViewer.Core.Services;
using MedicalViewer.Data;
using MedicalViewer.Data.Repositories;
using MedicalViewer.UI.Forms;

namespace MedicalViewer.UI;

internal static class Program
{
    [STAThread]
    static void Main()
    {
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);

        var services = ConfigureServices();
        using var provider = services.BuildServiceProvider();

        // Verify DB connectivity on startup
        var db = provider.GetRequiredService<DatabaseConnection>();
        if (!db.TestConnectionAsync().GetAwaiter().GetResult())
        {
            MessageBox.Show(
                "Cannot connect to the PostgreSQL database.\n\n" +
                "Check your connection string in appsettings.json and ensure the server is running.",
                "Database Connection Error",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
            return;
        }

        Application.Run(provider.GetRequiredService<MainForm>());
    }

    private static IServiceCollection ConfigureServices()
    {
        var config = new ConfigurationBuilder()
            .SetBasePath(AppContext.BaseDirectory)
            .AddJsonFile("appsettings.json", optional: false)
            .Build();

        var services = new ServiceCollection();

        // Configuration
        services.AddSingleton<IConfiguration>(config);

        // Logging
        services.AddLogging(builder =>
        {
            builder.SetMinimumLevel(LogLevel.Debug);
            builder.AddDebug();
            builder.AddConsole();
        });

        // Database
        var connStr = config.GetConnectionString("Default")
            ?? throw new InvalidOperationException("Connection string 'Default' not found.");
        services.AddSingleton(new DatabaseConnection(connStr));

        // Repositories
        services.AddScoped<IPatientRepository, PatientRepository>();
        services.AddScoped<IStudyRepository, StudyRepository>();
        services.AddScoped<ISeriesRepository, SeriesRepository>();
        services.AddScoped<IDicomFileRepository, DicomFileRepository>();
        services.AddScoped<IAnnotationRepository, AnnotationRepository>();

        // Core services
        services.AddSingleton<WindowLevelService>();
        services.AddScoped<DicomParserService>();
        services.AddScoped<IRenderingPipeline, RenderingPipelineService>();
        services.AddScoped<AnnotationService>();

        // Forms
        services.AddTransient<MainForm>();
        services.AddTransient<PatientSearchForm>();

        return services;
    }
}
