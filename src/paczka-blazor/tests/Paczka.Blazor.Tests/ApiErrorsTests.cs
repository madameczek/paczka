using System.Reflection;
using Paczka.Blazor.Core;
using Paczka.Contracts;

namespace Paczka.Blazor.Tests;

public sealed class ApiErrorsTests
{
    [Fact]
    public void From_400_ReturnsEveryFieldErrorOnItsPath()
    {
        var problem = new ApiProblem(null, new()
        {
            ["PointCode"] = [ValidationMessages.Required],
            ["Sender.Email"] = [ValidationMessages.Email, "At most 254 characters."],
        });

        ApiErrors.From(new ApiException(400, problem)).Should().Equal(
            new FieldError("pointCode", new Message(Key.ErrorRequired)),
            new FieldError("sender.email", new Message(Key.ErrorEmail)),
            new FieldError("sender.email", new Message(Key.ErrorTooLong, "max", "254")));
    }

    [Fact]
    public void From_422KnownCode_ReturnsItsField() =>
        ApiErrors.From(new ApiException(422, new ApiProblem("COD_NOT_AVAILABLE", null))).Should().Equal(
            new FieldError("cashOnDeliveryAmount", new Message(Key.ErrorCodUnavailable)));

    [Fact]
    public void From_422UnknownCode_ReturnsOneMessageWithTheCode() =>
        ApiErrors.From(new ApiException(422, new ApiProblem("NEW_CODE", null))).Should().Equal(
            new FieldError(null, new Message(Key.ErrorUnknownCode, "code", "NEW_CODE")));

    [Theory]
    [InlineData(0, Key.ErrorNoConnection)]
    [InlineData(400, Key.ErrorGeneral)]
    [InlineData(429, Key.ErrorTooManyRequests)]
    [InlineData(500, Key.ErrorGeneral)]
    [InlineData(503, Key.ErrorDatabase)]
    public void From_OtherStatus_ReturnsOneMessageForTheForm(int status, string key) =>
        ApiErrors.From(new ApiException(status)).Should().Equal(new FieldError(null, new Message(key)));

    [Fact]
    public void ToMessage_EveryMessageOfTheContract_IsTranslated()
    {
        var messages = new[] { typeof(ValidationMessages), typeof(ValidationPatterns) }
            .SelectMany(t => t.GetFields(BindingFlags.Public | BindingFlags.Static))
            .Where(f => f.DeclaringType == typeof(ValidationMessages) || f.Name.EndsWith("Message", StringComparison.Ordinal))
            .Select(f => ((string)f.GetRawConstantValue()!).Replace("{1}", "50", StringComparison.Ordinal))
            .ToList();

        messages.Should().HaveCountGreaterThan(8);
        messages.Where(m => ApiErrors.ToMessage(m).Key == Key.ErrorRaw).Should().BeEmpty();
    }

    [Fact]
    public void ToMessage_UnknownText_IsShownAsItIs() =>
        ApiErrors.ToMessage("New rule.").Should().Be(new Message(Key.ErrorRaw, "text", "New rule."));
}
