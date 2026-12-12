using NSubstitute;
using NSubstitute.ExceptionExtensions;
using ProcessingService.Application.MccDispatch;
using ProcessingService.Infrastructure.Persistence;
using ProcessingService.Tests.Support;
using Wonrich.MccIntake.Contracts.Queries;
using Xunit;
using static ProcessingService.Tests.Support.Builders;

namespace ProcessingService.Tests.Unit;

/// <summary>
/// Dispatch notes come from the MCC and Intake module; how much of each is unloaded is Processing's own.
/// </summary>
public sealed class RealMccDispatchClientTests
{
    private readonly ProcessingDbContext _db = TestDb.Create();
    private readonly IDispatchNoteQueries _notes = Substitute.For<IDispatchNoteQueries>();
    private readonly RealMccDispatchClient _sut;

    public RealMccDispatchClientTests() => _sut = new RealMccDispatchClient(_db, _notes);

    [Fact]
    public async Task A_dispatch_exists_only_when_mcc_and_intake_has_its_note()
    {
        _notes.FindAsync("DN-20260922-01", Arg.Any<CancellationToken>()).Returns(Note("DN-20260922-01"));

        Assert.True(await _sut.ExistsAsync(" dn-20260922-01 ", CancellationToken.None));
        Assert.False(await _sut.ExistsAsync("DN-20260922-02", CancellationToken.None));
        Assert.False(await _sut.ExistsAsync("20260922-01", CancellationToken.None));
    }

    [Fact]
    public async Task The_note_comes_back_with_its_date_as_yyyy_MM_dd()
    {
        _notes.FindAsync("DN-20260922-01", Arg.Any<CancellationToken>()).Returns(Note("DN-20260922-01", litres: 850m));

        var dispatch = await _sut.GetAsync("DN-20260922-01", CancellationToken.None);

        Assert.NotNull(dispatch);
        Assert.Equal(
            ("DN-20260922-01", "WP-CAB-1234", "2026-09-22", 850m, "manager-1"),
            (dispatch.Reference, dispatch.BowserRegistration, dispatch.DispatchDate, dispatch.TotalQuantityLitres, dispatch.DispatchedBy));
    }

    [Fact]
    public async Task The_list_leaves_out_dispatches_with_nothing_left_to_unload()
    {
        var tank = NewTank();
        await _db.SeedAsync(
            tank,
            NewRun(tank.Id, "DN-20260922-01", quantityKg: 1000m),
            NewRun(tank.Id, "DN-20260922-02", quantityKg: 400m),
            NewTrace("DN-20260922-03", 1000m, unloadedKg: 1000m));
        _notes.ListRecentAsync(30, Arg.Any<CancellationToken>()).Returns(
            [Note("DN-20260922-04"), Note("DN-20260922-03"), Note("DN-20260922-02"), Note("DN-20260922-01")]);

        var listed = await _sut.ListRecentAsync(10, CancellationToken.None);

        // 01 is unloaded by its run and 03 by the trace's running total; 02 has 600 left.
        Assert.Equal(["DN-20260922-04", "DN-20260922-02"], listed.Select(dispatch => dispatch.Reference).ToList());
    }

    [Fact]
    public async Task A_failure_to_read_mcc_and_intake_fails_the_check_rather_than_passing_it()
    {
        _notes.FindAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new InvalidOperationException("The database is down."));

        await Assert.ThrowsAsync<InvalidOperationException>(() => _sut.ExistsAsync("DN-20260922-01", CancellationToken.None));
        await Assert.ThrowsAsync<InvalidOperationException>(() => _sut.GetAsync("DN-20260922-01", CancellationToken.None));
    }

    private static DispatchNoteSummary Note(string reference, decimal litres = 1000m) =>
        new(reference, "WP-CAB-1234", new DateOnly(2026, 9, 22), litres, "manager-1", NowUtc);
}
