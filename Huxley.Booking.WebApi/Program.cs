using Huxley.Booking.Core.Configuration;
using Huxley.Itinerary.Domain;
using Huxley.Hosting.Configuration;
using Huxley.Metering.Core.Configuration;


namespace Huxley.Booking.WebApi;

public class Program
{
    public static void Main(string[] args)
    {
        var builder = WebApplication.CreateBuilder(args);

        // Add services to the container.
        builder.Services
            .AddControllers()
            .AddNewtonsoftJson(options =>
            {
                // Huxley.Itinerary.Domain own resolver. A local copy of it lived here while Domain was pinned
                // at 1.4.1, whose converter only matched the abstract base type so no type discriminator was
                // ever written. 1.6.9 matches every subtype itself, and keeping the copy meant hand-maintaining
                // its own discriminator list - which had already fallen eight types behind, channelCrossing
                // among them, so a crossing could not be read back at all.
                options.SerializerSettings.ContractResolver = new ItineraryContractResolver();
            })
            ;
        // Learn more about configuring Swagger/OpenAPI at https://aka.ms/aspnetcore/swashbuckle
        builder.Services.AddEndpointsApiExplorer();
        builder.Services.AddSwaggerGen();
        
        
        builder.Services.AddHuxleyWebHosting(builder.Configuration.GetSection("HostingConfiguration"));
        builder.Services.AddHuxleyMetering(builder.Configuration.GetSection("MeteringOptions"));
        builder.Services.AddMeteringMessaging();
      
        builder.Services.AddBookingCore(builder.Configuration);
        builder.Services.AddBookingCoreLogging("Booking.WebApi");

        var app = builder.Build();

        // Configure the HTTP request pipeline.
        // if (app.Environment.IsDevelopment())
        // {
        //     app.UseSwagger();
        //     app.UseSwaggerUI();
        // }

        // app.Use(async (context, next) =>
        // {
        //     context.Response.Headers.Append("X-Server-Name", Environment.MachineName);
        //     await next();
        // });
        app.UseHuxleyMetering();
        app.UseHttpsRedirection();
        app.UseAuthorization();
        app.UseHuxleyWebHosting();   
        app.MapControllers();
        app.Run();
    }
}