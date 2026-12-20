var builder = DistributedApplication.CreateBuilder(args);

var catalog = builder.AddProject<Projects.PlantCatalog_Api>("plant-catalog", launchProfileName: "http");
var harvest = builder.AddProject<Projects.PlantHarvest_Api>("plant-harvest", launchProfileName: "http");
var users = builder.AddProject<Projects.UserManagement_Api>("user-management", launchProfileName: "http");
var weather = builder.AddProject<Projects.GrowConditions_Api>("grow-conditions", launchProfileName: "http");
builder.AddProject<Projects.ImageCatalog_Api>("image-catalog", launchProfileName: "http");

// These services call each other at request time, not during startup.
harvest.WithEnvironment("Services__PlantCatalog.Api", catalog.GetEndpoint("http"))
       .WithEnvironment("Services__UserManagement.Api", users.GetEndpoint("http"));
users.WithEnvironment("Services__PlantHarvest.Api", harvest.GetEndpoint("http"))
     .WithEnvironment("Services__GrowConditions.Api", weather.GetEndpoint("http"));
weather.WithEnvironment("Services__UserManagement.Api", users.GetEndpoint("http"));

builder.AddProject<Projects.GardenLog_Mcp_Api>("gardenlog-mcp", launchProfileName: "http")
       .WithEnvironment("Services__PlantCatalog.Api", catalog.GetEndpoint("http"))
       .WithEnvironment("Services__PlantHarvest.Api", harvest.GetEndpoint("http"))
       .WithEnvironment("Services__UserManagement.Api", users.GetEndpoint("http"));

// Keep the browser's origin on the launch profile port registered with Auth0.
builder.AddProject<Projects.GardenLogWeb>("gardenlog-web", launchProfileName: "http")
       .WithEndpoint("http", endpoint => endpoint.IsProxied = false);

builder.Build().Run();
