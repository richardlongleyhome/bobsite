using BobSite.Infrastructure;
using BobSite.Services;
using BobSite.Site;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace BobSite.Pages;

/// <summary>
/// Rumkicks only: the "Don't Touch My Head" browser game (wwwroot/games/yeawon/game.js) and its top-5 leaderboard.
/// The game asks for the leaderboard and a round ticket as JSON (handlers Board and Ticket), and sends a top-5 score
/// with the player's name (handler Score). Every handler answers 404 while the page is switched off.
/// </summary>
[EnableRateLimiting(RateLimits.GameScores)]
public class GameModel(SiteContentService siteContent, GameScoreService scores) : BandPageModel(siteContent)
{
    public override string PageKey => PageKeys.Game;

    public sealed class ScoreInput
    {
        public string? Name { get; set; }
        public int Score { get; set; }
        public string? Ticket { get; set; }
    }

    /// <summary>The leaderboard, best first.</summary>
    public async Task<IActionResult> OnGetBoardAsync()
    {
        if (!await SiteContent.IsEnabledAsync(PageKey)) return NotFound();
        return Json(new { board = Lines(await scores.GetTopAsync()) });
    }

    /// <summary>A ticket for a round that is starting now, and the leaderboard as it stands.</summary>
    public async Task<IActionResult> OnGetTicketAsync()
    {
        if (!await SiteContent.IsEnabledAsync(PageKey)) return NotFound();
        return Json(new { ticket = scores.IssueTicket(), board = Lines(await scores.GetTopAsync()) });
    }

    /// <summary>A finished round's score and the player's name. The antiforgery token comes in a request header.</summary>
    public async Task<IActionResult> OnPostScoreAsync([FromBody] ScoreInput? input)
    {
        if (!await SiteContent.IsEnabledAsync(PageKey)) return NotFound();
        if (input is null) return BadRequest();

        var result = await scores.AddAsync(input.Name, input.Score, input.Ticket);
        if (result is null) return BadRequest();
        return Json(new { board = Lines(result.Board), rank = result.Rank });
    }

    private JsonResult Json(object value)
    {
        Response.Headers.CacheControl = "no-store";
        return new JsonResult(value);
    }

    private static IEnumerable<object> Lines(IEnumerable<GameScoreView> board) =>
        board.Select(s => new { name = s.Name, score = s.Score });
}
