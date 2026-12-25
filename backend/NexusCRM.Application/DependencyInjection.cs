using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using NexusCRM.Application.Activities;
using NexusCRM.Application.Audit;
using NexusCRM.Application.Auth;
using NexusCRM.Application.Automation;
using NexusCRM.Application.Common;
using NexusCRM.Application.Customers;
using NexusCRM.Application.Deals;
using NexusCRM.Application.Leads;
using NexusCRM.Application.Notifications;
using NexusCRM.Application.Organizations;
using NexusCRM.Application.Pipelines;
using NexusCRM.Application.Reports;
using NexusCRM.Application.Search;
using NexusCRM.Application.Tasks;

namespace NexusCRM.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddValidatorsFromAssemblyContaining<CreateLeadValidator>(ServiceLifetime.Singleton);

        services.AddScoped<WorkContext>();
        services.AddScoped<RecordAccess>();
        services.AddScoped<TenantClock>();
        services.AddScoped<EventRecorder>();
        services.AddScoped<Notifier>();
        services.AddScoped<EmailQueue>();
        services.AddScoped<SummaryCache>();

        services.AddScoped<AuthService>();
        services.AddScoped<SessionService>();
        services.AddScoped<OrganizationProvisioner>();
        services.AddScoped<OrganizationService>();
        services.AddScoped<MemberService>();
        services.AddScoped<InvitationService>();
        services.AddScoped<TeamService>();

        services.AddScoped<LeadService>();
        services.AddScoped<LeadConversionService>();
        services.AddScoped<LeadImportService>();
        services.AddScoped<ContactService>();
        services.AddScoped<CompanyService>();
        services.AddScoped<DealService>();
        services.AddScoped<PipelineService>();
        services.AddScoped<ActivityService>();
        services.AddScoped<TaskService>();
        services.AddScoped<TaskAlertService>();
        services.AddScoped<NotificationService>();
        services.AddScoped<SearchService>();
        services.AddScoped<DashboardService>();
        services.AddScoped<ReportService>();
        services.AddScoped<AuditService>();

        services.AddScoped<WorkflowService>();
        services.AddScoped<WorkflowEngine>();
        services.AddScoped<RecipientResolver>();
        services.AddScoped<IWorkflowActionHandler, AssignOwnerAction>();
        services.AddScoped<IWorkflowActionHandler, CreateTaskAction>();
        services.AddScoped<IWorkflowActionHandler, NotifyAction>();
        return services;
    }
}
