using GymManagementSystem.BLL.Services;
using GymManagementSystem.BLL.ViewModels.SessionSchedule;
using GymManagementSystem.DAL.Enums;
using GymManagementSystem.DAL.Models;
using GymManagementSystem.DAL.Models.ValueOfObjects;
using GymManagementSystem.Dbcontexts;
using Microsoft.Extensions.DependencyInjection;

namespace GymManagementSystem.Tests;

public class BookingRulesTests
{
    private sealed class Fixture : IAsyncDisposable
    {
        private readonly TestHost _host;
        private readonly IServiceScope _scope;

        public GymContext Context { get; }
        public ISessionScheduleService Schedule { get; }

        public Fixture()
        {
            _host = new TestHost();
            _scope = _host.CreateScope();
            Context = _scope.ServiceProvider.GetRequiredService<GymContext>();
            Schedule = _scope.ServiceProvider.GetRequiredService<ISessionScheduleService>();
        }

        public async Task<Member> AddMemberAsync(string email = "member@gym.com", string phone = "01012345678")
        {
            var member = new Member
            {
                Name = "Booking Member",
                Email = email,
                Phone = phone,
                DateOfBirth = new DateOnly(2000, 1, 1),
                Gender = Gender.Male,
                JoinDate = DateTime.UtcNow,
                Address = new Address { City = "Cairo", Street = "Test", BuildingNumber = 1 },
                AppUserId = Random.Shared.Next(1, 100000)
            };

            Context.Members.Add(member);
            await Context.SaveChangesAsync();
            return member;
        }

        public async Task<Session> AddSessionAsync(int capacity = 2, int minutesFromNow = 60)
        {
            var category = new Category { Name = "Fitness", CreatedAt = DateTime.UtcNow };
            var trainer = new Trainer
            {
                Name = "Coach",
                Email = $"coach{Random.Shared.Next(1, 100000)}@gym.com",
                Phone = "01111111111",
                DateOfBirth = new DateOnly(1990, 1, 1),
                Gender = Gender.Male,
                HireDate = DateTime.UtcNow,
                Speciality = Speciality.Bodybuilding,
                Address = new Address { City = "Cairo", Street = "Test", BuildingNumber = 1 },
                AppUserId = Random.Shared.Next(100001, 200000)
            };

            Context.Categories.Add(category);
            Context.Trainers.Add(trainer);
            await Context.SaveChangesAsync();

            var start = DateTime.UtcNow.AddMinutes(minutesFromNow);
            var session = new Session
            {
                Description = "Test session",
                Capacity = capacity,
                StartDate = start,
                EndDate = start.AddHours(1),
                CategoryId = category.ID,
                TrainerId = trainer.ID,
                CreatedAt = DateTime.UtcNow
            };

            Context.Sessions.Add(session);
            await Context.SaveChangesAsync();
            return session;
        }

        public async Task<Membership> AddMembershipAsync(Member member, DateTime start, DateTime end)
        {
            var membership = new Membership
            {
                MemberId = member.ID,
                PlanId = 1,
                StartDate = start,
                EndDate = end,
                CreatedAt = DateTime.UtcNow
            };

            Context.Memberships.Add(membership);
            await Context.SaveChangesAsync();
            return membership;
        }

        public static BookSessionViewModel BookingFor(int sessionId, int memberId) => new()
        {
            SessionId = sessionId,
            MemberId = memberId,
            CategoryName = "Fitness",
            TrainerName = "Coach",
            DateDisplay = "today",
            TimeRangeDisplay = "now"
        };

        public async ValueTask DisposeAsync()
        {
            _scope.Dispose();
            await _host.DisposeAsync();
        }
    }

    [Fact]
    public async Task Book_WithoutAnyMembership_Fails()
    {
        await using var fixture = new Fixture();
        var member = await fixture.AddMemberAsync();
        var session = await fixture.AddSessionAsync();

        var result = await fixture.Schedule.BookMemberAsync(Fixture.BookingFor(session.ID, member.ID));

        Assert.True(result.IsFailure);
        Assert.Contains("membership", result.ErrorMessage!, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Book_WithExpiredMembership_Fails()
    {
        await using var fixture = new Fixture();
        var member = await fixture.AddMemberAsync();
        var session = await fixture.AddSessionAsync();
        await fixture.AddMembershipAsync(member, DateTime.UtcNow.AddMonths(-3), DateTime.UtcNow.AddMonths(-1));

        var result = await fixture.Schedule.BookMemberAsync(Fixture.BookingFor(session.ID, member.ID));

        Assert.True(result.IsFailure);
        Assert.Contains("membership", result.ErrorMessage!, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Book_WithMembershipThatStartsAfterTheSession_Fails()
    {
        await using var fixture = new Fixture();
        var member = await fixture.AddMemberAsync();
        var session = await fixture.AddSessionAsync();
        await fixture.AddMembershipAsync(member, DateTime.UtcNow.AddMonths(1), DateTime.UtcNow.AddMonths(2));

        var result = await fixture.Schedule.BookMemberAsync(Fixture.BookingFor(session.ID, member.ID));

        Assert.True(result.IsFailure);
        Assert.Contains("membership", result.ErrorMessage!, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Book_IntoCompletedSession_Fails()
    {
        await using var fixture = new Fixture();
        var member = await fixture.AddMemberAsync();
        var session = await fixture.AddSessionAsync(minutesFromNow: -180);
        await fixture.AddMembershipAsync(member, DateTime.UtcNow.AddMonths(-1), DateTime.UtcNow.AddMonths(1));

        var result = await fixture.Schedule.BookMemberAsync(Fixture.BookingFor(session.ID, member.ID));

        Assert.True(result.IsFailure);
        Assert.Contains("completed", result.ErrorMessage!, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Book_WhenSessionIsFull_Fails()
    {
        await using var fixture = new Fixture();
        var first = await fixture.AddMemberAsync("a@gym.com", "01012345678");
        var second = await fixture.AddMemberAsync("b@gym.com", "01112345678");
        var session = await fixture.AddSessionAsync(capacity: 1);

        await fixture.AddMembershipAsync(first, DateTime.UtcNow.AddMonths(-1), DateTime.UtcNow.AddMonths(1));
        await fixture.AddMembershipAsync(second, DateTime.UtcNow.AddMonths(-1), DateTime.UtcNow.AddMonths(1));

        var firstBooking = await fixture.Schedule.BookMemberAsync(Fixture.BookingFor(session.ID, first.ID));
        Assert.True(firstBooking.IsSuccess, firstBooking.ErrorMessage);

        var secondBooking = await fixture.Schedule.BookMemberAsync(Fixture.BookingFor(session.ID, second.ID));

        Assert.True(secondBooking.IsFailure);
        Assert.Contains("capacity", secondBooking.ErrorMessage!, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Book_WithActiveMembership_Succeeds()
    {
        await using var fixture = new Fixture();
        var member = await fixture.AddMemberAsync();
        var session = await fixture.AddSessionAsync();
        await fixture.AddMembershipAsync(member, DateTime.UtcNow.AddMonths(-1), DateTime.UtcNow.AddMonths(1));

        var result = await fixture.Schedule.BookMemberAsync(Fixture.BookingFor(session.ID, member.ID));

        Assert.True(result.IsSuccess, result.ErrorMessage);
        Assert.Single(fixture.Context.Bookings);
    }

    [Fact]
    public async Task Book_TwiceForTheSameMember_Fails()
    {
        await using var fixture = new Fixture();
        var member = await fixture.AddMemberAsync();
        var session = await fixture.AddSessionAsync();
        await fixture.AddMembershipAsync(member, DateTime.UtcNow.AddMonths(-1), DateTime.UtcNow.AddMonths(1));

        var first = await fixture.Schedule.BookMemberAsync(Fixture.BookingFor(session.ID, member.ID));
        Assert.True(first.IsSuccess, first.ErrorMessage);

        var second = await fixture.Schedule.BookMemberAsync(Fixture.BookingFor(session.ID, member.ID));

        Assert.True(second.IsFailure);
    }
}
