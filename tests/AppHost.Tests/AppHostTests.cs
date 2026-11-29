// ============================================
// Copyright (c) 2026. All rights reserved.
// File Name :     AppHostTests.cs
// Company :       mpaulosky
// Author :        Teqslamer
// Solution Name : TicketManager
// Project Name :  AppHost.Tests
// =============================================

using Aspire.Hosting;

using Microsoft.Extensions.Logging;

namespace AppHost.Tests;

public class AppHostTests
{
	private static readonly TimeSpan DefaultTimeout = TimeSpan.FromSeconds(60);

	[Theory]
	[InlineData(null)]
	[InlineData("http")]
	public async Task WebResourceStartsTheWebProjectWithTheLaunchProfileAsked(string? webLaunchProfile)
	{
		// Arrange
		var cancellationToken = TestContext.Current.CancellationToken;
		var expectedProject = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "src", "Web", "Web.csproj"));
		using var launchProfile = new WebLaunchProfileOverride(webLaunchProfile);

		// Act
		var appHost = await DistributedApplicationTestingBuilder.CreateAsync<Projects.AppHost>(cancellationToken);
		await using var app = await appHost.BuildAsync(cancellationToken).WaitAsync(DefaultTimeout, cancellationToken);
		var model = app.Services.GetRequiredService<DistributedApplicationModel>();
		var web = model.Resources.Single(static r => r.Name == "web");

		// Assert
		// AppHost.cs names Web by a path string (AddDotnetProject), which the compiler doesn't check as it did Projects.Web.
		File.Exists(expectedProject).Should().BeTrue();
		Path.GetFullPath(web.Annotations.OfType<IProjectMetadata>().Single().ProjectPath).Should().Be(expectedProject);
		web.Annotations.OfType<ExcludeLaunchProfileAnnotation>().Should().BeEmpty();
		web.Annotations.OfType<LaunchProfileAnnotation>().Select(static a => a.LaunchProfileName).Should()
			.Equal(webLaunchProfile is null ? [] : [webLaunchProfile]);
	}

	[Fact]
	public async Task GetWebResourceRootReturnsOkStatusCode()
	{
		// Arrange
		var cancellationToken = TestContext.Current.CancellationToken;

		// Force Web's "http" launch profile for this test process only (not for
		// real local/dev `dotnet run`) -- the ASP.NET Core dev cert used by the
		// default "https" profile isn't trusted on CI runners.
		using var launchProfile = new WebLaunchProfileOverride("http");

		var appHost = await DistributedApplicationTestingBuilder.CreateAsync<Projects.AppHost>(cancellationToken);
		appHost.Services.AddLogging(logging =>
		{
			logging.SetMinimumLevel(LogLevel.Debug);
			logging.AddFilter(appHost.Environment.ApplicationName, LogLevel.Debug);
			logging.AddFilter("Aspire.", LogLevel.Debug);
		});
		appHost.Services.ConfigureHttpClientDefaults(clientBuilder =>
		{
			clientBuilder.AddStandardResilienceHandler();
		});

		await using var app = await appHost.BuildAsync(cancellationToken).WaitAsync(DefaultTimeout, cancellationToken);
		await app.StartAsync(cancellationToken).WaitAsync(DefaultTimeout, cancellationToken);

		// Act
		using var httpClient = app.CreateHttpClient("web");
		await app.ResourceNotifications.WaitForResourceHealthyAsync("web", cancellationToken)
			.WaitAsync(DefaultTimeout, cancellationToken);
		using var response = await httpClient.GetAsync("/", cancellationToken);

		// Assert
		response.StatusCode.Should().Be(HttpStatusCode.OK);
	}
}

/// <summary>
/// Sets WEB_LAUNCH_PROFILE, which AppHost.cs reads when it builds the model, and puts back the value it had when
/// disposed, so one test's launch profile doesn't reach the next. The tests that use it are in one class, which xUnit
/// runs one at a time, because the variable is process-wide.
/// </summary>
internal sealed class WebLaunchProfileOverride : IDisposable
{
	private const string Name = "WEB_LAUNCH_PROFILE";
	private readonly string? _previous = Environment.GetEnvironmentVariable(Name);

	public WebLaunchProfileOverride(string? value)
	{
		Environment.SetEnvironmentVariable(Name, value);
	}

	public void Dispose()
	{
		Environment.SetEnvironmentVariable(Name, _previous);
	}
}
