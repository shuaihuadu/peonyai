// Copyright (c) ShuaiHua Du. All rights reserved.

using System.Globalization;
using System.Reflection;
using System.Resources;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using PeonyAI.Api.Errors;

namespace PeonyAI.Tests;

[TestClass]
public sealed class ApiErrorCatalogTests
{
    [TestMethod]
    [DataRow("")]
    [DataRow("en-US")]
    public void Catalog_ContainsUniqueCodesWithCompleteTranslations(string resourceCulture)
    {
        // Arrange
        ResourceManager resourceManager = new("PeonyAI.Api.Resources.ErrorMessages", typeof(ApiProblemDetailsFactory).Assembly);
        CultureInfo culture = CultureInfo.GetCultureInfo(resourceCulture);
        HashSet<string> codes = new(StringComparer.Ordinal);

        // Act
        ErrorDescriptor[] descriptors = typeof(PeonyErrors).GetProperties(BindingFlags.Public | BindingFlags.Static)
            .Where(static property => property.PropertyType == typeof(ErrorDescriptor))
            .Select(static property => (ErrorDescriptor)property.GetValue(null)!)
            .ToArray();
        ResourceSet? translations = resourceManager.GetResourceSet(culture, createIfNotExists: true, tryParents: false);

        // Assert
        Assert.IsNotEmpty(descriptors);
        Assert.IsNotNull(translations, $"Missing resource set '{resourceCulture}'.");
        foreach (ErrorDescriptor descriptor in descriptors)
        {
            Assert.IsFalse(string.IsNullOrWhiteSpace(descriptor.Code));
            Assert.IsTrue(codes.Add(descriptor.Code), $"Duplicate error code '{descriptor.Code}'.");
            Assert.IsFalse(string.IsNullOrWhiteSpace(translations.GetString($"{descriptor.Code}.title")), $"Missing title for '{descriptor.Code}'.");
            Assert.IsFalse(string.IsNullOrWhiteSpace(translations.GetString($"{descriptor.Code}.detail")), $"Missing detail for '{descriptor.Code}'.");
        }
    }

    [TestMethod]
    [DataRow("zh-CN", ErrorKind.InvalidRequest, 400, "请求无效")]
    [DataRow("en-US", ErrorKind.InvalidRequest, 400, "Invalid request")]
    [DataRow("zh-CN", ErrorKind.NotFound, 404, "未找到资源")]
    [DataRow("en-US", ErrorKind.NotFound, 404, "Resource not found")]
    [DataRow("en-US", ErrorKind.Internal, 500, "Internal error")]
    public void MissingTranslation_UsesLocalizedFallbackWithoutChangingErrorIdentity(string language, ErrorKind kind, int status, string title)
    {
        // Arrange
        CultureInfo originalCulture = CultureInfo.CurrentUICulture;
        ErrorDescriptor descriptor = new("test.missing_translation", kind);
        DefaultHttpContext context = new();

        try
        {
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(language);

            // Act
            ProblemDetails problem = ApiProblemDetailsFactory.Create(context, descriptor);

            // Assert
            Assert.AreEqual(status, problem.Status);
            Assert.AreEqual(descriptor.Code, problem.Extensions["code"]);
            Assert.AreEqual($"urn:peonyai:error:{descriptor.Code}", problem.Type);
            Assert.AreEqual(title, problem.Title);
            Assert.IsFalse(string.IsNullOrWhiteSpace(problem.Detail));
            Assert.AreEqual(language, context.Response.Headers.ContentLanguage.ToString());
        }
        finally
        {
            CultureInfo.CurrentUICulture = originalCulture;
        }
    }
}
