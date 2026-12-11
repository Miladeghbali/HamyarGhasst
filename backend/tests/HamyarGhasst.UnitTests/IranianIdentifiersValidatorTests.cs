using HamyarGhasst.Domain.Common;

namespace HamyarGhasst.UnitTests;

public class IranianIdentifiersValidatorTests
{
    [Theory]
    [InlineData("0013542419", true)]
    [InlineData("0451234561", true)]
    [InlineData("0010537260", true)]
    [InlineData("1111111111", false)]
    [InlineData("0000000000", false)]
    [InlineData("1234567890", false)]
    [InlineData("001354241", false)]
    [InlineData("abcdefghij", false)]
    public void IsValidNationalCode_ValidatesChecksumAndFormat(string code, bool expected)
    {
        Assert.Equal(expected, IranianIdentifiersValidator.IsValidNationalCode(code));
    }

    [Theory]
    [InlineData("09123456789", true, "09123456789")]
    [InlineData("+989123456789", true, "09123456789")]
    [InlineData("00989123456789", true, "09123456789")]
    [InlineData("989123456789", true, "09123456789")]
    [InlineData("9123456789", true, "09123456789")]
    [InlineData("08123456789", false, "")]
    [InlineData("0912345", false, "")]
    public void TryNormalizeMobileNumber_NormalizesAndValidates(string input, bool expected, string expectedNormalized)
    {
        var ok = IranianIdentifiersValidator.TryNormalizeMobileNumber(input, out var normalized);
        Assert.Equal(expected, ok);
        if (expected)
            Assert.Equal(expectedNormalized, normalized);
    }

    [Fact]
    public void IsValidCompanyNationalId_AcceptsValidAndRejectsInvalid()
    {
        // Construct a mathematically valid 11-digit company national ID for verification
        var validId = BuildValidCompanyId("1400123456");
        Assert.True(IranianIdentifiersValidator.IsValidCompanyNationalId(validId));
        Assert.False(IranianIdentifiersValidator.IsValidCompanyNationalId("11111111111"));
        Assert.False(IranianIdentifiersValidator.IsValidCompanyNationalId("14001234569")); // wrong check digit if != valid
    }

    private static string BuildValidCompanyId(string firstTenDigits)
    {
        int[] weights = [29, 27, 23, 19, 17, 29, 27, 23, 19, 17];
        var controlOffset = (firstTenDigits[9] - '0') + 2;
        var sum = 0;
        for (var i = 0; i < 10; i++)
            sum += ((firstTenDigits[i] - '0') + controlOffset) * weights[i];
        var rem = sum % 11;
        if (rem == 10) rem = 0;
        return firstTenDigits + rem;
    }
}
