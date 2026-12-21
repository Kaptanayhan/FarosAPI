using System;

namespace FarosAPI.WebApi.HostAdmin.Services
{
    public interface IGoogleCredentialProvider
    {
        string GetServiceAccountJson(Guid? tenantId = null);
    }
}