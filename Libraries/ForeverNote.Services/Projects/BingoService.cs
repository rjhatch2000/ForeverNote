using ForeverNote.Core.Data;
using ForeverNote.Core.Domain.Projects;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace ForeverNote.Services.Projects
{
    /// <param name="Position">Like B2: the letter of the column and the number of the row</param>
    /// <param name="Task">Null when the square is free, or when the task was deleted</param>
    /// <param name="IsDone">Since the card was made, also when it has to be done again by now</param>
    /// <param name="IsBingo">In a line that is full</param>
    public record BingoSquare(string Position, ProjectTask Task, bool IsFree, bool IsDone, bool IsBingo)
    {
        public bool IsGone => !IsFree && Task == null;
    }

    public record BingoState(BingoCard Card, IList<BingoSquare> Squares)
    {
        public bool IsBingo => Squares.Any(x => x.IsBingo);

        /// <summary>The square that was drawn and isn't done yet, or null</summary>
        public BingoSquare Drawn => Squares.FirstOrDefault(x => x.Task != null && x.Task.Id == Card.TaskId && !x.IsDone);

        /// <summary>What can be drawn: not the ones that wait on something</summary>
        public IList<BingoSquare> Left => Squares.Where(x => x.Task != null && !x.IsDone && !x.Task.IsWaitingOn).ToList();
    }

    /// <summary>
    /// Bingo with tasks. What is done isn't kept on the card, so it doesn't matter where a task is checked.
    /// </summary>
    public class BingoService
    {
        public const string LETTERS = "BINGO";
        public static readonly IReadOnlyList<int> Sizes = [3, 4, 5];

        private readonly IRepository<BingoCard> _cardRepository;
        private readonly IRepository<TaskCompletion> _completionRepository;
        private readonly HatService _hatService;
        private readonly ProjectService _projectService;

        public BingoService(IRepository<BingoCard> cardRepository, IRepository<TaskCompletion> completionRepository, HatService hatService, ProjectService projectService)
        {
            _cardRepository = cardRepository;
            _completionRepository = completionRepository;
            _hatService = hatService;
            _projectService = projectService;
        }

        /// <summary>
        /// With an odd size, the square in the middle is free
        /// </summary>
        public static int GetTaskCount(int size) => size * size - size % 2;

        /// <summary>
        /// The places in rows, columns and diagonals that are full
        /// </summary>
        /// <param name="isDone">Row by row</param>
        public static ISet<int> FindBingo(int size, IList<bool> isDone)
        {
            var numbers = Enumerable.Range(0, size).ToList();
            return numbers.Select(row => numbers.Select(x => row * size + x))
                .Concat(numbers.Select(column => numbers.Select(x => x * size + column)))
                .Append(numbers.Select(x => x * size + x))
                .Append(numbers.Select(x => x * size + size - 1 - x))
                .Where(line => line.All(x => isDone[x]))
                .SelectMany(x => x)
                .ToHashSet();
        }

        /// <returns>Null when there is no card</returns>
        public async Task<BingoState> GetState()
        {
            var card = await _cardRepository.Table.OrderByDescending(x => x.CreatedOnUtc).FirstOrDefaultAsync();
            if (card == null)
                return null;

            var ids = card.TaskIds.Where(x => x != "").ToList();
            var tasks = (await _projectService.GetTasksById(ids)).ToDictionary(x => x.Id);
            // A repeating task can be open again
            var doneIds = (await _completionRepository.Table.Where(x => ids.Contains(x.TaskId) && x.DoneOnUtc >= card.CreatedOnUtc).Select(x => x.TaskId).ToListAsync()).ToHashSet();
            doneIds.UnionWith(tasks.Values.Where(x => x.CompletedOnUtc != null).Select(x => x.Id));
            var isDone = card.TaskIds.Select(x => x == "" || tasks.ContainsKey(x) && doneIds.Contains(x)).ToList();
            var bingo = FindBingo(card.Size, isDone);
            return new BingoState(card, card.TaskIds.Select((id, i) =>
                new BingoSquare($"{LETTERS[i % card.Size]}{i / card.Size + 1}", tasks.GetValueOrDefault(id), id == "", isDone[i], bingo.Contains(i))).ToList());
        }

        /// <summary>
        /// The tasks in a hat that can be on a card: no rewards, because one of those is the prize
        /// </summary>
        /// <param name="hat">Null for all tasks</param>
        public async Task<IList<ProjectTask>> GetTasks(Hat hat, DateOnly today)
        {
            var projects = (await _projectService.GetProjects()).ToDictionary(x => x.Id);
            return (await _hatService.GetTasks(hat ?? new Hat(), today)).Where(x => !RewardService.IsReward(x, projects.GetValueOrDefault(x.ProjectId ?? ""))).ToList();
        }

        public Task<IList<ProjectTask>> GetRewards(DateOnly today) => _hatService.GetTasks(new Hat { IsReward = true }, today);

        /// <summary>
        /// Makes a new card, instead of the one that there is
        /// </summary>
        /// <param name="rewardId">Null for a surprise</param>
        /// <returns>False when the hat doesn't have enough tasks</returns>
        public async Task<bool> Create(Hat hat, int size, string rewardId, DateOnly today)
        {
            var ids = (await GetTasks(hat, today)).Select(x => x.Id).ToArray();
            if (ids.Length < GetTaskCount(size))
                return false;

            Random.Shared.Shuffle(ids);
            var squares = ids.Take(GetTaskCount(size)).ToList();
            if (size % 2 == 1)
                squares.Insert(squares.Count / 2, "");
            var card = new BingoCard { Size = size, TaskIds = squares, HatId = hat?.Id, RewardId = rewardId, CreatedOnUtc = DateTime.UtcNow };
            _ = await _cardRepository.InsertAsync(card);
            await _cardRepository.DeleteManyAsync(x => x.Id != card.Id);
            return true;
        }

        /// <summary>
        /// Draws one of the squares that are left, another one than before if there is one
        /// </summary>
        public async Task Draw(BingoState state)
        {
            var left = state.Left;
            var others = left.Where(x => x.Task.Id != state.Card.TaskId).ToList();
            var from = others.Count > 0 ? others : left;
            state.Card.TaskId = from.Count == 0 ? null : from[Random.Shared.Next(from.Count)].Task.Id;
            await Save(state.Card);
        }

        /// <summary>
        /// Puts other tasks in the squares of tasks that were deleted. When there are no others, those become free.
        /// </summary>
        public async Task Refill(BingoCard card, IEnumerable<string> goneIds, DateOnly today)
        {
            var others = (await GetTasks(await _hatService.GetHat(card.HatId ?? ""), today)).Select(x => x.Id).Except(card.TaskIds).ToArray();
            Random.Shared.Shuffle(others);
            var next = new Queue<string>(others);
            var gone = goneIds.ToHashSet();
            card.TaskIds = card.TaskIds.Select(x => gone.Contains(x) ? next.TryDequeue(out var id) ? id : "" : x).ToList();
            await Save(card);
        }

        public async Task Save(BingoCard card)
        {
            card.UpdatedOnUtc = DateTime.UtcNow;
            _ = await _cardRepository.UpdateAsync(card);
        }
    }
}
