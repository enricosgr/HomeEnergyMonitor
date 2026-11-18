using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace EnergyMonitor.Api.Hubs;

/// <summary>Real-time readings. Server pushes "reading" messages; only authenticated users can connect.</summary>
[Authorize]
public class LiveHub : Hub;
