// ============================================
// Copyright (c) 2026. All rights reserved.
// File Name :     AppHost.cs
// Company :       mpaulosky
// Author :        Teqslamer
// Solution Name : TicketManager
// Project Name :  AppHost
// =============================================

var builder = DistributedApplication.CreateBuilder(args);

// Real local/dev runs use Web's default (https) launch profile. AppHost.Tests
// overrides this to "http" via the WEB_LAUNCH_PROFILE env var before it spins
// up the app, since the local ASP.NET Core dev cert isn't trusted on CI runners.
// The override only applies when the env var is actually set: otherwise Web
// starts with its default launch profile, as AddDotnetProject does without options.
var webLaunchProfile = Environment.GetEnvironmentVariable("WEB_LAUNCH_PROFILE");

// The path is relative to this project's folder: keep it in step with AppHost.csproj's ProjectReference to Web, which
// builds Web before the AppHost.
const string webProjectPath = "../Web/Web.csproj";
if (string.IsNullOrEmpty(webLaunchProfile))
{
	builder.AddDotnetProject("web", webProjectPath);
}
else
{
	builder.AddDotnetProject("web", webProjectPath, options => options.LaunchProfileName = webLaunchProfile);
}

builder.Build().Run();
