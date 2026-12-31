using Gradebook.Core.Data;
using Gradebook.Core.Security;
using Gradebook.Core.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Gradebook.Core;

public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Registers everything the app needs. A desktop app has one user, so Singleton is right.
    /// A web app must pass Scoped, so that every visitor gets a separate login session.
    /// </summary>
    public static IServiceCollection AddGradebookCore(this IServiceCollection services, string databasePath,
        ServiceLifetime lifetime = ServiceLifetime.Singleton)
    {
        void Add<T>(Func<IServiceProvider, T>? create = null) where T : class =>
            services.Add(create is null
                ? new ServiceDescriptor(typeof(T), typeof(T), lifetime)
                : new ServiceDescriptor(typeof(T), create, lifetime));

        services.AddSingleton(TimeProvider.System);
        Add<AppSession>();
        Add(sp => new GradebookContextFactory(databasePath, sp.GetRequiredService<AppSession>()));
        Add<IDbContextFactory<GradebookContext>>(sp => sp.GetRequiredService<GradebookContextFactory>());
        Add<AuthService>();
        Add<ProgrammeService>();
        Add<StudentService>();
        Add<SubjectService>();
        Add<DashboardService>();
        Add<SampleDataService>();
        return services;
    }
}
