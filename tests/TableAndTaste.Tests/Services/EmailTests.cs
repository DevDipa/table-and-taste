using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using TableAndTaste.Web.Controllers;
using TableAndTaste.Web.Data;
using TableAndTaste.Web.Models.Contact;
using TableAndTaste.Web.Models.Domain;
using TableAndTaste.Web.Services;
using Xunit;

namespace TableAndTaste.Tests.Services;

public sealed class EmailOptionsTests
{
    [Theory]
    [InlineData("guest@example.com", true)]
    [InlineData("guest+tag@example.co.uk", true)]
    [InlineData("bad", false)]
    [InlineData("a\r\nBcc: victim@example.com@example.com", false)]
    [InlineData("guest@example.com\r\nBcc: victim@example.com", false)]
    public void IsValidAddress_RejectsInvalidAndInjectedAddresses(string value, bool expected)
    {
        Assert.Equal(expected, EmailOptions.IsValidAddress(value));
    }

    [Fact]
    public void ValidateForSmtp_RequiresCredentials()
    {
        var options = new EmailOptions();
        var ex = Assert.Throws<InvalidOperationException>(() => options.ValidateForSmtp());
        Assert.Contains("UserName", ex.Message);
    }
}

public sealed class EmailTemplatesTests
{
    [Fact]
    public void ReservationInquiry_HtmlEncodesCustomerInput()
    {
        var html = EmailTemplates.ReservationInquiry(new ReservationInquiry(
            "<script>alert(1)</script>",
            "guest@example.com",
            null,
            2,
            "Friday 7pm",
            "Hello",
            "Birtamode",
            90,
            true,
            "Dinner"));

        Assert.Contains("&lt;script&gt;", html);
        Assert.DoesNotContain("<script>", html);
        Assert.Contains("Birtamode", html);
    }

    [Fact]
    public void ContactMessage_EscapesMessageLineBreaks()
    {
        var html = EmailTemplates.ContactMessage(new ContactInquiry("A", "a@b.com", null, "line1\nline2"));
        Assert.Contains("line1<br />line2", html);
    }
}

public sealed class MockEmailSender : IEmailSender
{
    public List<EmailMessage> Messages { get; } = [];
    public bool FailNextSend { get; set; }

    public Task SendAsync(string to, string subject, string htmlBody, CancellationToken cancellationToken = default)
        => SendAsync(new EmailMessage { To = to, Subject = subject, HtmlBody = htmlBody }, cancellationToken);

    public Task SendAsync(EmailMessage message, CancellationToken cancellationToken = default)
    {
        if (FailNextSend)
        {
            FailNextSend = false;
            throw new EmailDeliveryException("Mock delivery failure.", new InvalidOperationException());
        }

        Messages.Add(message);
        return Task.CompletedTask;
    }
}

public sealed class ContactControllerTests
{
    private static readonly EmailOptions TestEmailOptions = new()
    {
        FromAddress = "tableandtaste.local@gmail.com",
        RestaurantInbox = "restaurant@example.com"
    };

    [Fact]
    public async Task Reserve_WithValidInput_PersistsReservationAndSendsEmails()
    {
        await using var db = CreateDbContext();
        var branch = await SeedBranchAsync(db);
        var sender = new MockEmailSender();
        var controller = CreateController(db, sender);

        var result = await controller.Reserve(new ReservationInquiryInput
        {
            BranchId = branch.Id,
            Name = "Guest",
            Email = "guest@example.com",
            Phone = "1234567",
            PartySize = 2,
            PreferredDate = DateOnly.FromDateTime(DateTime.Now.AddDays(1)),
            PreferredTime = new TimeOnly(19, 0),
            Occasion = "Dinner",
            Message = "Window seat please."
        }, CancellationToken.None);

        Assert.IsType<RedirectToActionResult>(result);
        Assert.Equal(2, sender.Messages.Count);
        Assert.Equal("restaurant@example.com", sender.Messages[0].To);
        Assert.Equal("guest@example.com", sender.Messages[0].ReplyTo);
        Assert.Equal("guest@example.com", sender.Messages[1].To);

        var reservation = await db.Reservations.SingleAsync();
        Assert.Equal(ReservationStatus.Pending, reservation.Status);
        Assert.Equal("Guest", reservation.GuestName);
        Assert.Equal(2, reservation.PartySize);
        Assert.Equal("Dinner", reservation.Occasion);
    }

    [Fact]
    public async Task Reserve_WithHeaderInjection_DoesNotPersistOrSend()
    {
        await using var db = CreateDbContext();
        var branch = await SeedBranchAsync(db);
        var sender = new MockEmailSender();
        var controller = CreateController(db, sender);

        var result = await controller.Reserve(new ReservationInquiryInput
        {
            BranchId = branch.Id,
            Name = "Guest",
            Email = "guest@example.com\r\nBcc: victim@example.com",
            PartySize = 2,
            PreferredDate = DateOnly.FromDateTime(DateTime.Now.AddDays(1)),
            PreferredTime = new TimeOnly(19, 0)
        }, CancellationToken.None);

        Assert.IsType<ViewResult>(result);
        Assert.Empty(sender.Messages);
        Assert.Empty(db.Reservations);
    }

    [Fact]
    public async Task Message_WhenDeliveryFails_SurfacesErrorInsteadOfSuccess()
    {
        await using var db = CreateDbContext();
        var sender = new MockEmailSender { FailNextSend = true };
        var controller = CreateController(db, sender);

        var result = await controller.Message(new ContactInquiryInput
        {
            Name = "Guest",
            Email = "guest@example.com",
            Message = "Hello"
        }, CancellationToken.None);

        var view = Assert.IsType<ViewResult>(result);
        Assert.Empty(sender.Messages);
        Assert.True(view.ViewData.ModelState.ErrorCount > 0);
    }

    private static ContactController CreateController(ApplicationDbContext db, MockEmailSender sender)
    {
        var controller = new ContactController(
            db,
            sender,
            Options.Create(TestEmailOptions),
            NullLogger<ContactController>.Instance,
            new AuditLogService(db));

        controller.ControllerContext = new ControllerContext
        {
            HttpContext = new Microsoft.AspNetCore.Http.DefaultHttpContext()
        };
        controller.TempData = new Microsoft.AspNetCore.Mvc.ViewFeatures.TempDataDictionary(
            controller.HttpContext,
            new TestTempDataProvider());
        return controller;
    }

    private static ApplicationDbContext CreateDbContext()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase($"contact-tests-{Guid.NewGuid():N}")
            .Options;
        return new ApplicationDbContext(options);
    }

    private static async Task<Branch> SeedBranchAsync(ApplicationDbContext db)
    {
        var org = new RestaurantOrganization { Name = "Table & Taste", BrandName = "Table & Taste", Status = "Active", TimeZone = "Asia/Kathmandu" };
        var branch = new Branch { Organization = org, Name = "Birtamode", Code = "BRT", Status = "Active", TimeZone = "Asia/Kathmandu" };
        db.RestaurantOrganizations.Add(org);
        db.Branches.Add(branch);
        await db.SaveChangesAsync();
        return branch;
    }

    private sealed class TestTempDataProvider : Microsoft.AspNetCore.Mvc.ViewFeatures.ITempDataProvider
    {
        public IDictionary<string, object?> LoadTempData(Microsoft.AspNetCore.Http.HttpContext context) => new Dictionary<string, object?>();
        public void SaveTempData(Microsoft.AspNetCore.Http.HttpContext context, IDictionary<string, object?> values) { }
    }
}
