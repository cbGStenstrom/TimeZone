using MediatR;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using TimeKeeper.Domain.Models.DTOs;
using TimeKeeper.Domain.Queries;
using TimeKeeper.Domain.Services;
using TimeKeeper.Domain.Services.Interfaces;
using Xunit;

namespace TimeKeeper.Domain.Tests;

public class ActivityInsightServiceTests
{
    private const string ValidReply =
        "{\"headline\":\"Busy week\",\"insights\":[{\"category\":\"focus\",\"title\":\"T\",\"detail\":\"D\",\"severity\":\"info\"}]," +
        "\"recommendations\":[\"Rest\"],\"standUp\":{\"previousWorkdayNotes\":[\"Did A\"],\"todayNotes\":[\"Do B\"]}}";

    private static readonly DateOnly Monday = new(2026, 10, 12);

    [Fact]
    public async Task ValidJsonIsMappedToSuccessfulResult()
    {
        var llm = new FakeLlmClient { Reply = ValidReply };
        var service = Create(llm, new FakeMediator());

        var result = await service.GetInsightsAsync(Monday, Monday);

        Assert.True(result.Success);
        Assert.Equal("Busy week", result.Headline);
        Assert.Single(result.Insights);
        Assert.Equal("focus", result.Insights[0].Category);
        Assert.Equal(new[] { "Rest" }, result.Recommendations);
        Assert.Equal("fake-model", result.Model);
    }

    [Fact]
    public async Task FencedJsonIsAccepted()
    {
        var llm = new FakeLlmClient { Reply = "```json\n" + ValidReply + "\n```" };

        var result = await Create(llm, new FakeMediator()).GetInsightsAsync(Monday, Monday);

        Assert.True(result.Success);
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("")]
    [InlineData("null")]
    public async Task MalformedJsonReturnsFailedResult(string reply)
    {
        var llm = new FakeLlmClient { Reply = reply };

        var result = await Create(llm, new FakeMediator()).GetInsightsAsync(Monday, Monday);

        Assert.False(result.Success);
        Assert.False(string.IsNullOrWhiteSpace(result.ErrorMessage));
    }

    [Fact]
    public async Task ClientExceptionsReturnFailedResults()
    {
        foreach (Exception ex in new Exception[]
                 {
                     new TimeoutException(), new HttpRequestException("boom"), new TaskCanceledException()
                 })
        {
            var llm = new FakeLlmClient { Failure = ex };

            var result = await Create(llm, new FakeMediator()).GetInsightsAsync(Monday, Monday);

            Assert.False(result.Success);
            Assert.NotNull(result.ErrorMessage);
        }
    }

    [Fact]
    public async Task CallerCancellationPropagates()
    {
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        var llm = new FakeLlmClient { Failure = new OperationCanceledException(cts.Token) };

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => Create(llm, new FakeMediator()).GetInsightsAsync(Monday, Monday, cts.Token));
    }

    [Theory]
    [InlineData(false, "key")]
    [InlineData(true, null)]
    [InlineData(true, "  ")]
    public async Task DisabledOrMissingKeyMakesNoCall(bool enabled, string? key)
    {
        var llm = new FakeLlmClient { Reply = ValidReply };
        var mediator = new FakeMediator();
        var service = Create(llm, mediator, new ActivityInsightOptions { Enabled = enabled, ApiKey = key });

        var insights = await service.GetInsightsAsync(Monday, Monday);
        var standUp = await service.GetStandUpNotesAsync(Monday);

        Assert.False(insights.Success);
        Assert.False(standUp.Success);
        Assert.Equal(0, llm.CallCount);
        Assert.Empty(mediator.Requests);
    }

    [Fact]
    public async Task PromptContainsSummaryAndCapsWorkItems()
    {
        var llm = new FakeLlmClient { Reply = ValidReply };
        var mediator = new FakeMediator
        {
            Summary = new ActivityInsightSummaryDto
            {
                TotalMinutes = 777,
                TopWorkItems = Enumerable.Range(1, 5)
                    .Select(i => new ActivityInsightWorkItemDto { Title = "Item" + i, ProjectKey = "JCAM" }).ToList()
            }
        };
        var service = Create(llm, mediator, new ActivityInsightOptions { ApiKey = "k", MaxWorkItems = 2 });

        await service.GetInsightsAsync(Monday, Monday);

        Assert.Equal(ActivityInsightService.SystemPrompt, llm.SystemPrompt);
        Assert.Contains("777", llm.UserPrompt);
        Assert.Contains("Item2", llm.UserPrompt);
        Assert.DoesNotContain("Item3", llm.UserPrompt);
        var query = Assert.Single(mediator.Requests);
        Assert.Equal(2, query.MaxWorkItems);
    }

    [Theory]
    [InlineData(false, 0)]
    [InlineData(true, 2)]
    public async Task AccomplishmentsAreOptInAndCapped(bool include, int expectedSent)
    {
        var llm = new FakeLlmClient { Reply = ValidReply };
        var mediator = new FakeMediator
        {
            Summary = new ActivityInsightSummaryDto
            {
                Accomplishments = Enumerable.Range(1, 4)
                    .Select(i => new ActivityInsightAccomplishmentDto { Text = "Secret" + i }).ToList()
            }
        };
        var options = new ActivityInsightOptions { ApiKey = "k", IncludeAccomplishments = include, MaxAccomplishments = 2 };

        await Create(llm, mediator, options).GetInsightsAsync(Monday, Monday);

        Assert.Equal(expectedSent, Enumerable.Range(1, 4).Count(i => llm.UserPrompt.Contains("Secret" + i)));
        Assert.Equal(include, mediator.Requests[0].IncludeAccomplishments);
    }

    [Fact]
    public void PreviousWorkdaySkipsWeekendAndTimeAwayDays()
    {
        // Mon 2026-10-12 is today. Fri 10-09 has only PTO, Sat 10-10 has work, Thu 10-08 has real work.
        var totals = new[]
        {
            Day(new DateOnly(2026, 10, 8), 120, 120),
            Day(new DateOnly(2026, 10, 9), 480, 0),
            Day(new DateOnly(2026, 10, 10), 60, 60),
            Day(Monday, 30, 30)
        };

        Assert.Equal(new DateOnly(2026, 10, 8), ActivityInsightService.ResolvePreviousWorkday(Monday, totals));
        Assert.Null(ActivityInsightService.ResolvePreviousWorkday(Monday, totals.Skip(1)));
        Assert.Equal(new DateOnly(2026, 10, 9),
                     ActivityInsightService.ResolvePreviousWorkday(Monday, [Day(new DateOnly(2026, 10, 9), 60, 60)]));
    }

    [Fact]
    public async Task StandUpUsesPreviousWorkdayAndToday()
    {
        var llm = new FakeLlmClient { Reply = ValidReply };
        var mediator = new FakeMediator
        {
            Summary = new ActivityInsightSummaryDto
            {
                DailyTotals = [Day(new DateOnly(2026, 10, 9), 480, 0), Day(new DateOnly(2026, 10, 8), 200, 200)]
            }
        };

        var result = await Create(llm, mediator).GetStandUpNotesAsync(Monday);

        Assert.True(result.Success);
        Assert.Equal(new DateOnly(2026, 10, 8), result.StandUp!.PreviousWorkday);
        Assert.Equal(new[] { "Did A" }, result.StandUp.PreviousWorkdayNotes);
        Assert.Equal(new[] { "Do B" }, result.StandUp.TodayNotes);
        Assert.Contains("2026-10-08", llm.UserPrompt);
        Assert.Contains("2026-10-12", llm.UserPrompt);
    }

    private static ActivityInsightDailyTotalDto Day(DateOnly date, int total, int work) =>
        new() { Date = date, TotalMinutes = total, WorkMinutes = work };

    private static ActivityInsightService Create(FakeLlmClient llm, FakeMediator mediator,
                                                 ActivityInsightOptions? options = null) =>
        new(new ActivityInsightServiceOptions(mediator, llm,
            Options.Create(options ?? new ActivityInsightOptions { ApiKey = "test-key" }),
            NullLogger<ActivityInsightService>.Instance));

    private sealed class FakeLlmClient : ILlmClient
    {
        public int CallCount { get; private set; }
        public Exception? Failure { get; set; }
        public string ModelName => "fake-model";
        public string Reply { get; set; } = "{}";
        public string SystemPrompt { get; private set; } = "";
        public string UserPrompt { get; private set; } = "";

        public Task<string> GetJsonCompletionAsync(string systemPrompt, string userPrompt,
                                                   CancellationToken cancellationToken = default)
        {
            this.CallCount++;
            this.SystemPrompt = systemPrompt;
            this.UserPrompt = userPrompt;
            return this.Failure is null ? Task.FromResult(this.Reply) : Task.FromException<string>(this.Failure);
        }
    }

    private sealed class FakeMediator : IMediator
    {
        public List<GetActivityInsightSummary> Requests { get; } = [];
        public ActivityInsightSummaryDto Summary { get; set; } = new();

        public Task<TResponse> Send<TResponse>(IRequest<TResponse> request, CancellationToken cancellationToken = default)
        {
            this.Requests.Add((GetActivityInsightSummary)(object)request);
            return Task.FromResult((TResponse)(object)Clone(this.Summary));
        }

        // The service mutates the returned summary, so each call gets its own copy.
        private static ActivityInsightSummaryDto Clone(ActivityInsightSummaryDto s) => new()
        {
            TotalMinutes = s.TotalMinutes,
            DailyTotals = [.. s.DailyTotals],
            TopWorkItems = [.. s.TopWorkItems],
            Accomplishments = [.. s.Accomplishments]
        };

        public Task Send<TRequest>(TRequest request, CancellationToken cancellationToken = default)
            where TRequest : IRequest => throw new NotSupportedException();
        public Task<object?> Send(object request, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
        public IAsyncEnumerable<TResponse> CreateStream<TResponse>(IStreamRequest<TResponse> request,
            CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public IAsyncEnumerable<object?> CreateStream(object request, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
        public Task Publish(object notification, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
        public Task Publish<TNotification>(TNotification notification, CancellationToken cancellationToken = default)
            where TNotification : INotification => throw new NotSupportedException();
    }
}
