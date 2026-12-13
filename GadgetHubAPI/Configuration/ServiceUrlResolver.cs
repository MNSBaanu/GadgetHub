namespace GadgetHubAPI.Configuration
{
    public class ServiceUrlResolver
    {
        private readonly IConfiguration _configuration;
        private readonly IHostEnvironment _environment;

        public ServiceUrlResolver(IConfiguration configuration, IHostEnvironment environment)
        {
            _configuration = configuration;
            _environment = environment;
        }

        // Decided by the hosting environment, not the request's Host header, so a request cannot change which
        // services this app talks to. Deployed sites run as Production; local runs are Development (launchSettings).
        public bool IsProductionHost => !_environment.IsDevelopment();

        public ServiceUrlsOptions GetUrls()
        {
            if (IsProductionHost)
            {
                return new ServiceUrlsOptions
                {
                    ElectroCom = "https://gadgethub-electrocom.runasp.net",
                    TechWorld = "https://gadgethub-techworld.runasp.net",
                    GadgetCentral = "https://gadgethub-gadgetcentral.runasp.net",
                    GadgetHubWeb = "https://gadgethub.runasp.net"
                };
            }

            return new ServiceUrlsOptions
            {
                ElectroCom = _configuration["ServiceUrls:ElectroCom"] ?? "http://localhost:7077",
                TechWorld = _configuration["ServiceUrls:TechWorld"] ?? "http://localhost:7102",
                GadgetCentral = _configuration["ServiceUrls:GadgetCentral"] ?? "http://localhost:7007",
                GadgetHubWeb = _configuration["ServiceUrls:GadgetHubWeb"] ?? "http://localhost:7234"
            };
        }
    }
}
