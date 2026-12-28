using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using QuotesApi.BackgroundJobs;
using QuotesApi.Models;
using QuotesApi.Repositories;

namespace Quotes.Tests.Unit.BackgroundJobs;

public class QuoteCleanupServiceTests
{
    private static readonly TimeSpan _timeout = TimeSpan.FromSeconds(5);

    [Fact]
    public async Task StopAsync_JobsQueued_FinishesThemFirst()
    {
        // Arrange
        var started = new TaskCompletionSource();
        var release = new TaskCompletionSource();
        var finished = new List<int>();
        var repository = Substitute.For<ICollectionRepository>();
        repository.GetContainingQuoteAsync(Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns(async call =>
            {
                var ct = call.Arg<CancellationToken>();
                started.TrySetResult();
                await release.Task.WaitAsync(ct);
                ct.ThrowIfCancellationRequested();
                finished.Add(call.Arg<int>());
                return (IReadOnlyList<Collection>)[];
            });
        var queue = new QuoteCleanupQueue();
        using var worker = CreateWorker(queue, repository);
        queue.TryEnqueue(1);
        queue.TryEnqueue(2);
        queue.TryEnqueue(3);
        await worker.StartAsync(CancellationToken.None);
        await started.Task.WaitAsync(_timeout);

        // Act
        var stop = worker.StopAsync(CancellationToken.None);
        var stoppedEarly = stop.IsCompleted;
        release.SetResult();
        await stop.WaitAsync(_timeout);

        // Assert
        stoppedEarly.Should().BeFalse();
        finished.Should().Equal(1, 2, 3);
    }

    [Fact]
    public async Task ExecuteAsync_JobThrows_ProcessesNextJob()
    {
        // Arrange
        var secondStarted = new TaskCompletionSource();
        var repository = Substitute.For<ICollectionRepository>();
        repository.GetContainingQuoteAsync(1, Arg.Any<CancellationToken>())
            .Returns(Task.FromException<IReadOnlyList<Collection>>(new InvalidOperationException("boom")));
        repository.GetContainingQuoteAsync(2, Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                secondStarted.TrySetResult();
                return Task.FromResult<IReadOnlyList<Collection>>([]);
            });
        var queue = new QuoteCleanupQueue();
        using var worker = CreateWorker(queue, repository);

        // Act
        await worker.StartAsync(CancellationToken.None);
        queue.TryEnqueue(1);
        queue.TryEnqueue(2);

        // Assert
        await secondStarted.Task.WaitAsync(_timeout);
        await worker.StopAsync(CancellationToken.None).WaitAsync(_timeout);
    }

    [Fact]
    public async Task StopAsync_JobHangsPastLimit_ReturnsAndLeavesTheRestQueued()
    {
        // Arrange
        var started = new TaskCompletionSource();
        var repository = Substitute.For<ICollectionRepository>();
        repository.GetContainingQuoteAsync(Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns(async call =>
            {
                started.TrySetResult();
                await Task.Delay(Timeout.Infinite, call.Arg<CancellationToken>());
                return (IReadOnlyList<Collection>)[];
            });
        var queue = new QuoteCleanupQueue();
        using var worker = CreateWorker(queue, repository, TimeSpan.FromMilliseconds(200));
        queue.TryEnqueue(1);
        queue.TryEnqueue(2);
        await worker.StartAsync(CancellationToken.None);
        await started.Task.WaitAsync(_timeout);

        // Act
        await worker.StopAsync(CancellationToken.None).WaitAsync(_timeout);

        // Assert
        queue.Count.Should().Be(1);
    }

    [Fact]
    public async Task ExecuteAsync_ConcurrencyConflict_RetriesTheJob()
    {
        // Arrange
        var retried = new TaskCompletionSource();
        var calls = 0;
        var repository = Substitute.For<ICollectionRepository>();
        repository.GetContainingQuoteAsync(1, Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                if (++calls == 1)
                    throw new DbUpdateConcurrencyException();

                retried.TrySetResult();
                return Task.FromResult<IReadOnlyList<Collection>>([]);
            });
        var queue = new QuoteCleanupQueue();
        using var worker = CreateWorker(queue, repository);

        // Act
        await worker.StartAsync(CancellationToken.None);
        queue.TryEnqueue(1);

        // Assert
        await retried.Task.WaitAsync(_timeout);
        await worker.StopAsync(CancellationToken.None).WaitAsync(_timeout);
        calls.Should().Be(2);
    }

    [Fact]
    public async Task StopAsync_AfterDispose_DoesNotThrow()
    {
        // Arrange
        var worker = CreateWorker(new QuoteCleanupQueue(), Substitute.For<ICollectionRepository>());
        await worker.StartAsync(CancellationToken.None);
        worker.Dispose();

        // Act
        var stop = () => worker.StopAsync(CancellationToken.None);

        // Assert
        await stop.Should().NotThrowAsync();
    }

    private static QuoteCleanupService CreateWorker(
        IQuoteCleanupQueue queue, ICollectionRepository repository, TimeSpan? drainLimit = null)
    {
        var services = new ServiceCollection().AddSingleton(repository).BuildServiceProvider();
        return new QuoteCleanupService(queue, services.GetRequiredService<IServiceScopeFactory>(),
            NullLogger<QuoteCleanupService>.Instance, drainLimit);
    }
}
