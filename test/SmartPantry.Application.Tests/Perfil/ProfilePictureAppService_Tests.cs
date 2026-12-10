using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using Shouldly;
using SmartPantry.Perfil;
using Volo.Abp;
using Volo.Abp.BlobStoring;
using Xunit;

namespace SmartPantry.Application.Tests.Perfil;

public class ProfilePictureAppService_Tests
    : SmartPantryApplicationTestBase<SmartPantryApplicationTestModule>
{
    private readonly IBlobContainer<ProfilePictureContainer> _container =
        Substitute.For<IBlobContainer<ProfilePictureContainer>>();

    protected override void AfterAddApplication(IServiceCollection services)
    {
        services.AddSingleton(_container);
    }

    private IProfilePictureAppService Service =>
        ServiceProvider.GetRequiredService<IProfilePictureAppService>();

    [Fact]
    public async Task GetAsync_returns_null_when_user_has_no_picture()
    {
        _container.ExistsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(false));

        var result = await Service.GetAsync();

        result.ShouldBeNull();
    }

    [Fact]
    public async Task GetAsync_recognizes_a_stored_jpeg()
    {
        var jpeg = new byte[] { 0xFF, 0xD8, 0xFF };
        _container.ExistsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(true));
        _container.GetAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<Stream>(new MemoryStream(jpeg)));

        var result = await Service.GetAsync();

        result.ShouldNotBeNull();
        result!.ContentType.ShouldBe("image/jpeg");
        result.Base64.ShouldBe(System.Convert.ToBase64String(jpeg));
    }

    [Fact]
    public async Task GetAsync_recognizes_a_stored_webp()
    {
        var webp = new byte[] { (byte)'R', (byte)'I', (byte)'F', (byte)'F', 0, 0, 0, 0, (byte)'W', (byte)'E', (byte)'B', (byte)'P' };
        _container.ExistsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(true));
        _container.GetAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<Stream>(new MemoryStream(webp)));

        var result = await Service.GetAsync();

        result.ShouldNotBeNull();
        result!.ContentType.ShouldBe("image/webp");
        result.Base64.ShouldBe(System.Convert.ToBase64String(webp));
    }

    [Fact]
    public async Task SaveAsync_stores_a_valid_png_for_the_current_user()
    {
        var png = new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A };

        await Service.SaveAsync(new ProfilePictureDto
        {
            ContentType = "image/png",
            Base64 = System.Convert.ToBase64String(png)
        });

        await _container.Received(1).SaveAsync(
            Arg.Is<string>(key => key.Length == 32),
            Arg.Any<Stream>(),
            true,
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SaveAsync_rejects_content_that_is_not_an_image()
    {
        await Should.ThrowAsync<BusinessException>(() => Service.SaveAsync(new ProfilePictureDto
        {
            ContentType = "image/png",
            Base64 = System.Convert.ToBase64String(new byte[] { 1, 2, 3 })
        }));

        await _container.DidNotReceiveWithAnyArgs()
            .SaveAsync(default!, default!, default, default);
    }

    [Fact]
    public async Task SaveAsync_rejects_malformed_base64()
    {
        await Should.ThrowAsync<BusinessException>(() => Service.SaveAsync(new ProfilePictureDto
        {
            ContentType = "image/png",
            Base64 = "%%%not-base64%%%"
        }));
    }

    [Fact]
    public async Task SaveAsync_rejects_a_content_type_that_does_not_match_the_image()
    {
        await Should.ThrowAsync<BusinessException>(() => Service.SaveAsync(new ProfilePictureDto
        {
            ContentType = "image/jpeg",
            Base64 = System.Convert.ToBase64String(
                new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A })
        }));
    }

    [Fact]
    public async Task SaveAsync_rejects_a_null_picture()
    {
        var service = new ProfilePictureAppService(_container);

        await Should.ThrowAsync<BusinessException>(() => service.SaveAsync(null!));
    }

    [Fact]
    public async Task DeleteAsync_deletes_the_current_users_picture()
    {
        await Service.DeleteAsync();

        await _container.Received(1).DeleteAsync(
            Arg.Is<string>(key => key.Length == 32),
            Arg.Any<CancellationToken>());
    }
}
