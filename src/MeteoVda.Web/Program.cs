using MeteoVda.Web;

return await Service.RunAsync(args, Settings.FromEnvironment(), Console.Out);
