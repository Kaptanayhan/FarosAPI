using DevExpress.ExpressApp.WebApi.Services;
using FarosAPI.WebApi.Common.Entities;
using FarosAPI.WebApi.Modules.WORKORDER.Entities;

namespace FarosAPI.WebApi.Modules.WORKORDER
{
    public static class ModuleExtensions
    {
        public static WebApiOptions AddWorkOrderModule(this WebApiOptions options)
        {
            options.BusinessObject<JobRequest>();
            options.BusinessObject<JobItem>();
            options.BusinessObject<JobTemplate>();
            options.BusinessObject<JobTemplateItem>();
            options.BusinessObject<ChecklistItem>();
            return options;
        }
    }
}