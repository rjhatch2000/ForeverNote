using ForeverNote.Core.Data;
using ForeverNote.Core.Infrastructure;
using ForeverNote.Web.Common.Infrastructure;
using ForeverNote.Core.Infrastructure.Configuration;
using ForeverNote.Core.Infrastructure.Migrations;
using Microsoft.AspNetCore;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using System;

namespace ForeverNote.Web.Common.Startup
{
    public class StartupMigrations : IStartupApplication
    {
        public void ConfigureServices(IServiceCollection services, IConfiguration configuration)
        {
        }

        /// <summary>
        /// Configure the using 
        /// </summary>
        /// <param name="application">Builder for configuring an application's request pipeline</param>
        /// <param name="webHostEnvironment">WebHostEnvironment</param>
        public void Configure(IApplicationBuilder application, IWebHostEnvironment webHostEnvironment)
        {
            application.ApplicationServices.UpdateForeverNoteDatabase();
        }

        public int Priority => 1000;
        public bool BeforeConfigure => false;
    }
}
