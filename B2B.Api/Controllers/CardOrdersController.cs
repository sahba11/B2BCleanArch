using B2B.Application.Abstractions;
using B2B.Application.CardOrders;
using Microsoft.AspNetCore.Mvc;

namespace B2B.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public sealed class CardOrdersController : ControllerBase
{
    private readonly CreateCardOrderHandler _handler;
    private readonly ICardOrderRepository _cardOrderRepository;

    public CardOrdersController(
        CreateCardOrderHandler handler,
        ICardOrderRepository cardOrderRepository)
    {
        _handler = handler;
        _cardOrderRepository = cardOrderRepository;
    }

    [HttpPost]
    public async Task<IActionResult> Create(
        [FromBody] CreateCardOrderCommand request,
        CancellationToken cancellationToken)
    {
        var result = await _handler.HandleAsync(request, cancellationToken);
        return CreatedAtAction(nameof(GetById), new { id = result.Id }, result);
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetById(Guid id, CancellationToken cancellationToken)
    {
        var order = await _cardOrderRepository.GetByIdAsync(id, cancellationToken);
        if (order is null)
            return NotFound();

        return Ok(new
        {
            order.Id,
            order.CompanyName,
            order.CardCount,
            order.CreditLimitPerCard,
            order.TotalRequestedCreditLimit,
            order.Status,
            order.CreatedAtUtc,
            order.IssuedAtUtc
        });
    }
}