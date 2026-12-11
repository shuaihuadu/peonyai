// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI.Api.Errors;

[AttributeUsage(AttributeTargets.Method)]
internal sealed class SkipRestErrorHandlingAttribute : Attribute;
