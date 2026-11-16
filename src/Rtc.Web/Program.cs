using Rtc.Web.Infrastructure;
using Rtc.Web.Infrastructure.Email;

var builder = WebApplication.CreateBuilder( args );

builder.Services.AddRtcData( builder.Configuration );
builder.Services.AddSingleton<IEmailSender, LogEmailSender>();
builder.Services.AddRazorPages();

var app = builder.Build();

app.MapRazorPages();

app.Run();
