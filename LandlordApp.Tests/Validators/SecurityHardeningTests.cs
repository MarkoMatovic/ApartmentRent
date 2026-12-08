using System.IO.Compression;
using System.Text;
using FluentAssertions;
using Lander.src.Common.Validation;
using Lander.src.Modules.Communication.Implementation;
using Lander.src.Modules.Listings.Dtos.InputDto;
using Lander.src.Modules.Listings.Validators;
using Lander.src.Modules.Users.Dtos.InputDto;
using Lander.src.Modules.Users.Validators;

namespace LandlordApp.Tests.Validators;

// Regression tests for the findings of the December 2026 security test.

public class CommonPasswordTests
{
    [Theory]
    [InlineData("Password1")]
    [InlineData("P@ssw0rd2026")]
    [InlineData("Qwerty123")]
    [InlineData("Lozinka123!")]
    [InlineData("Summer2026")]
    [InlineData("Abc12345")]
    [InlineData("TrustNo1")]
    [InlineData("PasswordPassword1")]
    public void Well_known_passwords_are_common(string password) =>
        CommonPasswords.IsCommon(password).Should().BeTrue();

    [Theory]
    [InlineData("Stanar2026Kljuc")]
    [InlineData("Marko1234")]
    [InlineData("Kq9vLm2xTr")]
    [InlineData("NewPassword123!")]
    public void Other_passwords_are_not(string password) =>
        CommonPasswords.IsCommon(password).Should().BeFalse();

    [Fact]
    public void Registration_refuses_a_common_password_with_its_own_code()
    {
        var result = new UserRegistrationInputDtoValidator().Validate(new UserRegistrationInputDto
        {
            Email = "pw@example.test", Password = "Password1", FirstName = "Ana", LastName = "Test"
        });

        result.Errors.Should().ContainSingle(e => e.PropertyName == "Password")
            .Which.ErrorCode.Should().Be(ValidationCodes.PasswordTooCommon);
    }
}

public class ApartmentLimitsTests
{
    private static ApartmentInputDto Listing() => new()
    {
        Title = "Stan", Description = "Opis", Address = "Ulica 1", City = "Beograd", Rent = 400
    };

    [Fact]
    public void Negative_rent_is_refused_also_when_the_listing_type_is_left_out()
    {
        var dto = Listing(); dto.Rent = -500; dto.ListingType = null;
        new ApartmentInputDtoValidator().Validate(dto).Errors
            .Should().Contain(e => e.ErrorCode == ValidationCodes.RentMustBePositive);
    }

    [Fact]
    public void Absurd_room_count_and_size_are_refused()
    {
        var dto = Listing(); dto.NumberOfRooms = 100_000; dto.SizeSquareMeters = 2_000_000;
        var codes = new ApartmentInputDtoValidator().Validate(dto).Errors.Select(e => e.ErrorCode);
        codes.Should().Contain([ValidationCodes.TooManyRooms, ValidationCodes.SizeTooLarge]);
    }

    [Theory]
    [InlineData(-500, null, null)]
    [InlineData(null, -10, null)]
    [InlineData(null, null, 100_000)]
    public void Update_refuses_impossible_values(int? rent, int? size, int? rooms)
    {
        var dto = new ApartmentUpdateInputDto { Rent = rent, SizeSquareMeters = size, NumberOfRooms = rooms };
        new ApartmentUpdateInputDtoValidator().Validate(dto).IsValid.Should().BeFalse();
    }

    [Fact]
    public void Update_with_only_some_valid_fields_passes()
    {
        var dto = new ApartmentUpdateInputDto { Title = "Novi naslov", Rent = 450, SizeSquareMeters = 55, NumberOfRooms = 2 };
        new ApartmentUpdateInputDtoValidator().Validate(dto).IsValid.Should().BeTrue();
    }
}

public class ChatFileSafetyTests
{
    private const string PlainPdf =
        "%PDF-1.4\n1 0 obj << /Type /Catalog /Pages 2 0 R >> endobj\n" +
        "2 0 obj << /Type /Pages /Kids [] /Count 0 /Annots [<< /A << /S /URI /URI (https://example.test) >> >>] >> endobj\n%%EOF";

    private static byte[] Bytes(string s) => Encoding.Latin1.GetBytes(s);

    [Fact]
    public void A_plain_pdf_with_a_link_is_fine() =>
        ChatFileSafety.PdfHasActiveContent(Bytes(PlainPdf)).Should().BeFalse();

    [Theory]
    [InlineData("<< /S /JavaScript /JS (app.alert(1)) >>")]
    [InlineData("<< /OpenAction << /S /Launch /F (cmd.exe) >> >>")]
    [InlineData("<< /Names << /EmbeddedFiles 3 0 R >> >>")]
    [InlineData("<< /S /J#61vaScript /J#53 (x) >>")]
    public void Scripts_launch_actions_and_embedded_files_are_found(string dictionary) =>
        ChatFileSafety.PdfHasActiveContent(Bytes($"%PDF-1.7\n1 0 obj {dictionary} endobj\n%%EOF")).Should().BeTrue();

    [Fact]
    public void A_script_hidden_in_a_compressed_object_stream_is_found()
    {
        using var packed = new MemoryStream();
        using (var z = new ZLibStream(packed, CompressionLevel.Optimal, leaveOpen: true))
            z.Write(Bytes("<< /S /JavaScript /JS (app.alert(1)) >>"));
        var head = Bytes("%PDF-1.7\n4 0 obj << /Type /ObjStm /Filter /FlateDecode >>\nstream\n");
        var tail = Bytes("\nendstream\nendobj\n%%EOF");

        ChatFileSafety.PdfHasActiveContent([.. head, .. packed.ToArray(), .. tail]).Should().BeTrue();
    }

    [Fact]
    public void A_name_that_only_starts_like_JS_is_not_a_script() =>
        ChatFileSafety.PdfHasActiveContent(Bytes("%PDF-1.4\n1 0 obj << /JSONData (x) >> endobj")).Should().BeFalse();

    [Fact]
    public void The_eicar_test_signature_is_found_anywhere()
    {
        var file = Bytes("%PDF-1.4\n% X5O!P%@AP[4\\PZX54(P^)7CC)7}$EICAR-STANDARD-ANTIVIRUS-TEST-FILE!$H+H*\n");
        ChatFileSafety.ContainsEicar(file).Should().BeTrue();
        ChatFileSafety.ContainsEicar(Bytes(PlainPdf)).Should().BeFalse();
    }
}
