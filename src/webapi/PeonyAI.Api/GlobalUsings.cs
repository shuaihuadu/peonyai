// Copyright (c) ShuaiHua Du. All rights reserved.

global using System.Globalization;
global using System.Text;
global using System.Text.Json;
global using System.Text.Json.Serialization;
global using Microsoft.AspNetCore.Http.Features;
global using Microsoft.AspNetCore.Mvc;
global using Microsoft.AspNetCore.Mvc.Filters;
global using Microsoft.AspNetCore.Mvc.ModelBinding;
global using Microsoft.Extensions.AI;
global using OpenTelemetry;
global using OpenTelemetry.Metrics;
global using OpenTelemetry.Trace;
global using PeonyAI;
global using PeonyAI.Antigravity;
global using PeonyAI.Api.Extensions;
global using PeonyAI.Api.Http;
global using PeonyAI.Api.Middleware;
global using PeonyAI.ClaudeCode;
global using PeonyAI.Codex;
global using PeonyAI.Controllers;
global using PeonyAI.Endpoints.Requests;
global using PeonyAI.GithubCopilot;
global using PeonyAI.Models;
global using PeonyAI.PiAgent;
global using PeonyAI.Services;
