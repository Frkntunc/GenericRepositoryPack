using FluentAssertions;
using Shared.Constants;
using Shared.Helpers;
using System.Globalization;
using System.Reflection;

namespace UnitTest.Shared
{
    public class ResponseCodeTests
    {
        public static IEnumerable<object[]> AllCodes() =>
            typeof(ResponseCodes)
                .GetFields(BindingFlags.Public | BindingFlags.Static)
                .Where(f => f.IsLiteral && f.FieldType == typeof(string))
                .Select(f => new object[] { f.Name, (string)f.GetRawConstantValue()! });

        [Theory]
        [MemberData(nameof(AllCodes))]
        public void EveryCode_ExceptUnexpectedError_MapsToANon500Status(string name, string code)
        {
            var status = ResponseCodeMapper.GetHttpStatus(code);

            if (code == ResponseCodes.UnexpectedError)
                status.Should().Be(500);
            else
                status.Should().BeLessThan(500, $"{name} ({code}) bir istemci hatası/başarı kodu olmalı");
        }

        [Theory]
        [MemberData(nameof(AllCodes))]
        public void EveryCode_HasEnglishAndTurkishMessage(string name, string code)
        {
            var original = CultureInfo.CurrentUICulture;
            try
            {
                foreach (var culture in new[] { "en", "tr" })
                {
                    CultureInfo.CurrentUICulture = new CultureInfo(culture);
                    MessageResolver.TryGetResponseMessage(code, out var message)
                        .Should().BeTrue($"{name} ({code}) için '{culture}' mesajı olmalı");
                    message.Should().NotBeNullOrWhiteSpace();
                }
            }
            finally
            {
                CultureInfo.CurrentUICulture = original;
            }
        }

        [Fact]
        public void KnownCodes_MapToExpectedStatuses()
        {
            ResponseCodeMapper.GetHttpStatus(ResponseCodes.EmailOrPasswordWrong).Should().Be(401);
            ResponseCodeMapper.GetHttpStatus(ResponseCodes.InvalidRefreshToken).Should().Be(401);
            ResponseCodeMapper.GetHttpStatus(ResponseCodes.UserNotFound).Should().Be(404);
            ResponseCodeMapper.GetHttpStatus(ResponseCodes.EmailAlreadyExists).Should().Be(409);
            ResponseCodeMapper.GetHttpStatus(ResponseCodes.ValidationError).Should().Be(400);
            ResponseCodeMapper.GetHttpStatus("unknown-code").Should().Be(500);
            ResponseCodeMapper.GetHttpStatus(null).Should().Be(500);
        }
    }
}
