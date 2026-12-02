using System.Linq.Expressions;
using Api.Core.Responses;

namespace Api.Features.Categories;

public interface ICategoryService
{
  Task<ReturnModel<PagedResponse<CategoryResponseDto>>> GetAllAsync(
    Expression<Func<Category, bool>>? filter = null,
    Func<IQueryable<Category>, IOrderedQueryable<Category>>? orderBy = null,
    int pageNumber = 1,
    int pageSize = 10,
    bool enableTracking = false,
    bool withDeleted = false,
    CancellationToken cancellationToken = default);

  Task<ReturnModel<List<CategoryAdminListItemDto>>> GetAdminListAsync(
    CategoryAdminListQueryRequest query,
    string userRole,
    CancellationToken cancellationToken = default);

  Task<ReturnModel<CategoryResponseDto>> GetByIdAsync(
    int id,
    bool enableTracking = false,
    CancellationToken cancellationToken = default);

  Task<ReturnModel<CategoryResponseDto>> AddAsync(
    CreateCategoryRequest request,
    string userRole,
    CancellationToken cancellationToken = default);

  Task<ReturnModel<NoData>> UpdateAsync(
    UpdateCategoryRequest request,
    string userRole,
    CancellationToken cancellationToken = default);

  Task<ReturnModel<NoData>> RemoveAsync(
    int id,
    string userRole,
    CancellationToken cancellationToken = default);
}
