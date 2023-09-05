using Microsoft.AspNetCore.Authentication.JwtBearer;
using System.Threading.Tasks;

namespace ForeverNote.Services.Authentication
{
    public interface IJwtBearerUserAuthenticationService
    {
        Task<bool> Valid(TokenValidatedContext context);
        Task<string> ErrorMessage();
    }
}
