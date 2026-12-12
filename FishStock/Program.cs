using FishStock.Models;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddRazorPages();
builder.Services.AddControllers();
builder.Services.AddCors();
builder.Services.AddSingleton<MoveGen>();

var app = builder.Build();

var moveGen = app.Services.GetRequiredService<MoveGen>();
moveGen.IntialiseMoves();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles();

app.UseRouting();

app.UseCors(policy => policy.AllowAnyOrigin().AllowAnyMethod().AllowAnyHeader());
app.UseAuthorization();

app.MapControllers();
app.MapRazorPages();

app.Run();