using ForeverNote.Blazor.Services;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddRazorPages();
builder.Services.AddServerSideBlazor();
builder.Services.AddMemoryCache();
////builder.Services.AddSingleton<DataHolder>();

builder.Services.AddScoped<Bootstrap5.Services.BootstrapAppState>();
builder.Services.AddScoped<AppState>();

builder.Services.AddScoped<NotebookService>();
builder.Services.AddHttpClient<NotebookService>(client =>
{
    //TODO: Make this configurable
    client.BaseAddress = new Uri("https://localhost:7110/");
});

builder.Services.AddScoped<NoteService>();
builder.Services.AddHttpClient<NoteService>(client =>
{
    //TODO: Make this configurable
    client.BaseAddress = new Uri("https://localhost:7110/");
});

builder.Services.AddScoped<TrashService>();
builder.Services.AddHttpClient<TrashService>(client =>
{
    //TODO: Make this configurable
    client.BaseAddress = new Uri("https://localhost:7110/");
});

var app = builder.Build();

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error");
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}

app.UseHttpsRedirection();

app.UseStaticFiles();

app.UseRouting();

app.MapBlazorHub();
app.MapFallbackToPage("/_Host");

app.Run();
