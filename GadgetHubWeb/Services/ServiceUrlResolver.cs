namespace GadgetHubWeb.Services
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

        public string GadgetHubApi => Resolve(
            "ServiceUrls:GadgetHubApi",
            "https://gadgethub-gadgethub.runasp.net",
            "http://localhost:7091");

        public string ElectroCom => Resolve(
            "ServiceUrls:ElectroCom",
            "https://gadgethub-electrocom.runasp.net",
            "http://localhost:7077");

        public string TechWorld => Resolve(
            "ServiceUrls:TechWorld",
            "https://gadgethub-techworld.runasp.net",
            "http://localhost:7102");

        public string GadgetCentral => Resolve(
            "ServiceUrls:GadgetCentral",
            "https://gadgethub-gadgetcentral.runasp.net",
            "http://localhost:7007");

        private string Resolve(string configKey, string productionUrl, string localUrl)
        {
            if (IsProductionHost)
                return productionUrl;

            return _configuration[configKey] ?? localUrl;
        }
    }
}
