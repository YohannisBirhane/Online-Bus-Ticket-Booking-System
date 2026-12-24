using Bus_Ticket_mgmt.Services;

namespace Bus_Ticket_mgmt.Data
{
    internal static class ApiStoreRuntime
    {
        private static ApiClient? _client;

        public static ApiClient Client =>
            _client ?? throw new InvalidOperationException("The desktop data API has not been configured for this signed-in session.");

        public static void Configure(ApiClient client)
        {
            _client = client ?? throw new ArgumentNullException(nameof(client));
        }

        public static T Wait<T>(Task<T> task) => task.GetAwaiter().GetResult();

        public static void Wait(Task task) => task.GetAwaiter().GetResult();
    }
}
