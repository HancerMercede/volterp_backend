using EitherWay;
using Volterp.Application.DTOs.CostCenterDtos;
using Volterp.Application.Exceptions.AppErrors;
using Volterp.Application.Helpers;
using Volterp.Application.Interfaces;
using Volterp.Domain.Entities;

namespace Volterp.Application.Services;

/// <summary>The cost centres of a company: the label a line of the journal can carry.</summary>
public class CostCenterService(IUnitOfWork unitOfWork) : ICostCenterService
{
    public async Task<PagedResult<CostCenterDto>> GetAllAsync(int pageNumber, int pageSize, Guid companyId,
        CancellationToken ct = default)
    {
        var costCenters = await unitOfWork.CostCenters.GetAllAsync(companyId, pageNumber, pageSize, ct);
        return costCenters.MapTo<CostCenter, CostCenterDto>();
    }

    public async Task<Either<Error, CostCenterDto?>> GetByIdAsync(Guid id, Guid companyId,
        CancellationToken ct = default)
    {
        return await EitherAsync<Error, Guid>
            .FromRight(id)
            .Ensure(x => x != Guid.Empty, new Error(Constants.IdMustNotBeEmptyMessage))
            .FlatMap(async costCenterId => await unitOfWork.CostCenters.GetByIdAsync(costCenterId, ct),
                error => new Error(error.Message))
            // The cost centre of another company does not exist for this caller.
            .Map(costCenter => costCenter is not null && costCenter.CompanyId == companyId
                ? costCenter.MapTo<CostCenter, CostCenterDto>()
                : (CostCenterDto?)null)
            .Run();
    }

    public async Task<Either<Error, CostCenterDto>> CreateAsync(CreateCostCenterRequest request, Guid companyId,
        Guid? userId, CancellationToken ct = default)
    {
        return await EitherAsync<Error, CreateCostCenterRequest>
            .FromRight(request)
            .Ensure(r => !string.IsNullOrWhiteSpace(r.Code), new Error(Constants.CodeRequiredMessage))
            .Ensure(r => !string.IsNullOrEmpty(r.Name), new Error(Constants.NameRequiredMessage))
            .Map(r => r.Project())
            .Map(costCenter =>
            {
                costCenter.CompanyId = companyId;
                if (userId.HasValue)
                    costCenter.SetCreatedBy(userId.Value);
                return costCenter;
            })
            .FlatMap(async costCenter => await unitOfWork.CostCenters
                    .ExistsCodeAsync(companyId, costCenter.Code, null, ct)
                // The code is unique per company: another tenant may own the same code.
                ? Either<Error, CostCenter>.ToLeft(new Error(Constants.CodeAlreadyInUseMessage))
                : Either<Error, CostCenter>.ToRight(costCenter))
            .FlatMap(async costCenter =>
            {
                await unitOfWork.CostCenters.AddCostCenterAsync(costCenter, ct);
                await unitOfWork.CommitAsync(ct);
                return costCenter;
            }, ex => new Error(ex.Message))
            .Map(costCenter => costCenter.MapTo<CostCenter, CostCenterDto>())
            .Run();
    }

    public async Task<Either<Error, CostCenterDto>> UpdateAsync(Guid id, UpdateCostCenterRequest request,
        Guid companyId, Guid? userId, CancellationToken ct = default)
    {
        var projected = request.Project();

        return await EitherAsync<Error, Guid>
            .FromRight(id)
            .Ensure(x => x != Guid.Empty, new Error(Constants.IdMustNotBeEmptyMessage))
            .FlatMap(async costCenterId => await unitOfWork.CostCenters.GetByIdAsync(costCenterId, ct),
                error => new Error(error.Message))
            .Ensure(costCenter => costCenter is not null && costCenter.CompanyId == companyId,
                new Error(Constants.CostCenterNotFoundMessage))
            .Ensure(_ => !string.IsNullOrWhiteSpace(projected.Code),
                new Error(Constants.CodeRequiredMessage))
            .Ensure(_ => !string.IsNullOrEmpty(projected.Name),
                new Error(Constants.NameRequiredMessage))
            .FlatMap(async costCenter => await unitOfWork.CostCenters
                    .ExistsCodeAsync(companyId, projected.Code, id, ct)
                // The row being updated is excluded from the lookup: a cost centre may keep its own code.
                ? Either<Error, CostCenter>.ToLeft(new Error(Constants.CodeAlreadyInUseMessage))
                : Either<Error, CostCenter>.ToRight(costCenter!))
            .Map(costCenter =>
            {
                costCenter.Apply(c => c.MapFrom(projected));
                costCenter.MarkUpdated();
                if (userId.HasValue) costCenter.SetUpdatedBy(userId.Value);
                return costCenter;
            })
            .FlatMap(async costCenter =>
            {
                await unitOfWork.CostCenters.UpdateCostCenterAsync(costCenter, ct);
                await unitOfWork.CommitAsync(ct);
                return costCenter;
            }, error => new Error(error.Message))
            .Map(costCenter => costCenter.MapTo<CostCenter, CostCenterDto>())
            .Run();
    }

    public async Task<Either<Error, Unit>> DeleteAsync(Guid id, Guid companyId, CancellationToken ct = default)
    {
        return await EitherAsync<Error, Guid>
            .FromRight(id)
            .Ensure(x => x != Guid.Empty, new Error(Constants.IdMustNotBeEmptyMessage))
            .FlatMap(async costCenterId => Either<Error, CostCenter?>.ToRight(
                await unitOfWork.CostCenters.GetByIdAsync(costCenterId, ct)))
            .Ensure(costCenter => costCenter is not null && costCenter.CompanyId == companyId,
                new Error(Constants.CostCenterNotFoundMessage))
            .Map(costCenter => costCenter!)
            .FlatMap(async costCenter => await unitOfWork.CostCenters
                    .HasJournalLinesAsync(companyId, costCenter.Id, ct)
                // The ledger keeps the cost centre alive: a line would lose the label it carries.
                ? Either<Error, CostCenter>.ToLeft(new Error(Constants.CostCenterHasJournalLinesMessage))
                : Either<Error, CostCenter>.ToRight(costCenter))
            .FlatMap(async costCenter =>
            {
                await unitOfWork.CostCenters.DeleteCostCenterAsync(costCenter.Id, ct);
                await unitOfWork.CommitAsync(ct);
                return new Unit();
            }, error => new Error(error.Message))
            .Run();
    }
}
