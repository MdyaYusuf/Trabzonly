using System.Linq.Expressions;
using Api.Core.Exceptions;
using Api.Core.Helpers;
using Api.Core.Repositories;
using Api.Core.Responses;
using Api.Core.Security;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace Api.Features.Users;

public class UserService(
  IUserRepository _userRepository,
  IUserFollowRepository _userFollowRepository,
  UserMapper _mapper,
  UserBusinessRules _businessRules,
  IUnitOfWork _unitOfWork,
  IMemoryCache _memoryCache,
  IValidator<UpdateUserRequest> _updateValidator,
  IValidator<AdminUpdateUserRequest> _adminUpdateValidator,
  IValidator<ChangePasswordRequest> _changePasswordValidator) : IUserService
{
  private static readonly TimeSpan TopContributorsCacheDuration = TimeSpan.FromSeconds(60);
  public async Task<ReturnModel<PagedResponse<UserResponseDto>>> GetAllAsync(
    Guid currentUserId,
    string userRole,
    Expression<Func<User, bool>>? filter = null,
    Func<IQueryable<User>, IQueryable<User>>? include = null,
    Func<IQueryable<User>, IOrderedQueryable<User>>? orderBy = null,
    int pageNumber = 1,
    int pageSize = 10,
    bool enableTracking = false,
    bool withDeleted = false,
    CancellationToken cancellationToken = default)
  {
    _businessRules.UserMustBeOwnerOrAdmin(Guid.Empty, currentUserId, userRole);

    var (users, totalCount) = await _userRepository.GetPagedListAsync(
      pageNumber,
      pageSize,
      filter,
      include: include ?? (query => query.Include(u => u.Role)),
      orderBy: orderBy ?? (query => query.OrderByDescending(u => u.CreatedDate).ThenBy(u => u.Id)),
      enableTracking,
      withDeleted,
      cancellationToken);

    List<UserResponseDto> responseDtos = _mapper.EntityToResponseDtoList(users);
    var pagedResponse = new PagedResponse<UserResponseDto>(responseDtos, totalCount, pageNumber, pageSize);

    return new ReturnModel<PagedResponse<UserResponseDto>>()
    {
      Success = true,
      Message = "Kullanıcı listesi başarılı bir şekilde getirildi.",
      Data = pagedResponse,
      StatusCode = 200
    };
  }

  public async Task<ReturnModel<UserResponseDto>> GetAsync(
    Expression<Func<User, bool>> predicate,
    Guid currentUserId,
    string userRole,
    Func<IQueryable<User>, IQueryable<User>>? include = null,
    bool enableTracking = false,
    CancellationToken cancellationToken = default)
  {
    User? user = await _userRepository.GetAsync(
      predicate,
      include: query => query.Include(u => u.Role),
      enableTracking,
      cancellationToken);

    if (user == null)
    {
      return new ReturnModel<UserResponseDto>()
      {
        Success = true,
        Message = "Eşleşen kullanıcı bulunamadı.",
        Data = null,
        StatusCode = 200
      };
    }

    _businessRules.UserMustBeOwnerOrAdmin(user.Id, currentUserId, userRole);

    UserResponseDto response = _mapper.EntityToResponseDto(user);
    await PopulateFollowFieldsAsync(response, currentUserId, cancellationToken);

    return new ReturnModel<UserResponseDto>()
    {
      Success = true,
      Message = "Kullanıcı bilgileri başarılı bir şekilde getirildi.",
      Data = response,
      StatusCode = 200
    };
  }

  public async Task<ReturnModel<UserResponseDto>> GetByIdAsync(
    Guid id,
    Guid currentUserId,
    string userRole,
    Func<IQueryable<User>, IQueryable<User>>? include = null,
    bool enableTracking = false,
    CancellationToken cancellationToken = default)
  {
    User user = await _businessRules.GetUserIfExistAsync(
      id,
      include: query => query.Include(u => u.Role),
      enableTracking,
      cancellationToken);

    _businessRules.UserMustBeOwnerOrAdmin(user.Id, currentUserId, userRole);

    UserResponseDto response = _mapper.EntityToResponseDto(user);
    await PopulateFollowFieldsAsync(response, currentUserId, cancellationToken);

    return new ReturnModel<UserResponseDto>()
    {
      Success = true,
      Message = "Kullanıcı bilgileri başarılı bir şekilde getirildi.",
      Data = response,
      StatusCode = 200
    };
  }

  public async Task<ReturnModel<PublicUserProfileDto>> GetPublicByUsernameAsync(
    string username,
    Guid? currentUserId = null,
    CancellationToken cancellationToken = default)
  {
    _businessRules.UsernameMustNotBeEmpty(username);

    string normalizedUsername = username.Trim().ToLowerInvariant();

    var profile = await _userRepository.Query(enableTracking: false)
      .Where(u => u.IsActive && u.Username.ToLower() == normalizedUsername)
      .Select(u => new
      {
        u.Id,
        u.Username,
        u.Bio,
        u.DisplayTag,
        u.ProfileImageUrl,
        u.CreatedDate,
        FollowerCount = u.Followers.Count,
        FollowingCount = u.Following.Count,
        PostCount = u.Posts.Count(p => p.IsActive),
        SquadCount = u.Squads.Count,
        QuizAttemptCount = u.QuizResults.Count
      })
      .FirstOrDefaultAsync(cancellationToken);

    if (profile == null)
    {
      throw new NotFoundException("Kullanıcı bulunamadı.");
    }

    int? quizAveragePercent = null;

    if (profile.QuizAttemptCount > 0)
    {
      List<double> attemptPercents = await _userRepository.Query(enableTracking: false)
        .Where(u => u.Id == profile.Id)
        .SelectMany(u => u.QuizResults)
        .Select(r => new
        {
          r.Score,
          MaxPoints = r.Quiz.Questions.Sum(q => q.Points)
        })
        .Where(r => r.MaxPoints > 0)
        .Select(r => 100.0 * r.Score / r.MaxPoints)
        .ToListAsync(cancellationToken);

      if (attemptPercents.Count > 0)
      {
        quizAveragePercent = (int)Math.Round(attemptPercents.Average());
      }
    }

    bool? isFollowedByCurrentUser = null;

    if (currentUserId.HasValue && currentUserId.Value != profile.Id)
    {
      isFollowedByCurrentUser = await _userFollowRepository.AnyAsync(
        f => f.FollowerId == currentUserId.Value && f.FollowingId == profile.Id,
        cancellationToken);
    }

    PublicUserProfileDto response = new()
    {
      Id = profile.Id,
      Username = profile.Username,
      Bio = profile.Bio,
      DisplayTag = profile.DisplayTag,
      ProfileImageUrl = profile.ProfileImageUrl,
      CreatedDate = profile.CreatedDate,
      FollowerCount = profile.FollowerCount,
      FollowingCount = profile.FollowingCount,
      IsFollowedByCurrentUser = isFollowedByCurrentUser,
      PostCount = profile.PostCount,
      SquadCount = profile.SquadCount,
      QuizAttemptCount = profile.QuizAttemptCount,
      QuizAveragePercent = quizAveragePercent
    };

    return new ReturnModel<PublicUserProfileDto>()
    {
      Success = true,
      Message = "Herkese açık profil bilgileri başarılı bir şekilde getirildi.",
      Data = response,
      StatusCode = 200
    };
  }

  public async Task<ReturnModel<List<UserPreviewDto>>> GetTopContributorsAsync(
    int count,
    Func<IQueryable<User>, IQueryable<User>>? include = null,
    bool enableTracking = false,
    bool withDeleted = false,
    CancellationToken cancellationToken = default)
  {
    bool canCache = include == null && !enableTracking && !withDeleted;
    string cacheKey = $"users:top-contributors:{count}";

    if (canCache && _memoryCache.TryGetValue(cacheKey, out List<UserPreviewDto>? cached) && cached != null)
    {
      return new ReturnModel<List<UserPreviewDto>>()
      {
        Success = true,
        Message = "En çok katkıda bulunan kullanıcılar başarılı bir şekilde getirildi.",
        Data = cached,
        StatusCode = 200
      };
    }

    IQueryable<User> query = _userRepository.Query(enableTracking, withDeleted)
      .Where(u => u.IsActive);

    if (include != null)
    {
      query = include(query);
    }

    List<UserPreviewDto> response = await query
      .OrderByDescending(u => u.Posts.Count + u.Comments.Count)
      .Take(count)
      .Select(u => new UserPreviewDto
      {
        Id = u.Id,
        Username = u.Username,
        ProfileImageUrl = u.ProfileImageUrl,
        RoleName = u.Role.Name,
        PostCount = u.Posts.Count(p => p.IsActive),
        TotalLikeCount = u.Posts.Where(p => p.IsActive).Sum(p => p.LikeCount),
        FollowerCount = u.Followers.Count,
        FollowingCount = u.Following.Count,
        CreatedDate = u.CreatedDate
      })
      .ToListAsync(cancellationToken);

    if (canCache)
    {
      _memoryCache.Set(cacheKey, response, TopContributorsCacheDuration);
    }

    return new ReturnModel<List<UserPreviewDto>>()
    {
      Success = true,
      Message = "En çok katkıda bulunan kullanıcılar başarılı bir şekilde getirildi.",
      Data = response,
      StatusCode = 200
    };
  }

  public async Task<ReturnModel<CursorPagedResponse<UserPreviewDto>>> GetNewestMembersAsync(
    int count,
    DateTimeOffset? lastDateCursor = null,
    Guid? lastIdCursor = null,
    Func<IQueryable<User>, IQueryable<User>>? include = null,
    bool enableTracking = false,
    bool withDeleted = false,
    CancellationToken cancellationToken = default)
  {
    IQueryable<User> query = _userRepository.Query(enableTracking, withDeleted)
      .Where(u => u.IsActive);

    if (lastDateCursor.HasValue && lastIdCursor.HasValue)
    {
      DateTimeOffset cursorDate = lastDateCursor.Value;
      Guid cursorId = lastIdCursor.Value;

      query = query.Where(u =>
        u.CreatedDate < cursorDate ||
        (u.CreatedDate == cursorDate && u.Id.CompareTo(cursorId) < 0));
    }

    if (include != null)
    {
      query = include(query);
    }

    List<UserPreviewDto> users = await query
      .OrderByDescending(u => u.CreatedDate)
      .ThenByDescending(u => u.Id)
      .Take(count + 1)
      .Select(u => new UserPreviewDto
      {
        Id = u.Id,
        Username = u.Username,
        ProfileImageUrl = u.ProfileImageUrl,
        RoleName = u.Role.Name,
        PostCount = u.Posts.Count(p => p.IsActive),
        TotalLikeCount = u.Posts.Where(p => p.IsActive).Sum(p => p.LikeCount),
        FollowerCount = u.Followers.Count,
        FollowingCount = u.Following.Count,
        CreatedDate = u.CreatedDate
      })
      .ToListAsync(cancellationToken);

    bool hasNextPage = users.Count > count;
    List<UserPreviewDto> itemsToReturn = hasNextPage ? users.Take(count).ToList() : users;

    var pagedResponse = new CursorPagedResponse<UserPreviewDto>
    {
      Items = itemsToReturn,
      NextCursorDate = itemsToReturn.LastOrDefault()?.CreatedDate,
      NextCursorId = itemsToReturn.LastOrDefault()?.Id.ToString(),
      HasNextPage = hasNextPage
    };

    return new ReturnModel<CursorPagedResponse<UserPreviewDto>>()
    {
      Success = true,
      Message = "En yeni üyeler başarılı bir şekilde getirildi.",
      Data = pagedResponse,
      StatusCode = 200
    };
  }

  public async Task<ReturnModel<PagedResponse<UserAdminListItemDto>>> GetAdminListAsync(
    UserAdminListQueryRequest query,
    string userRole,
    CancellationToken cancellationToken = default)
  {
    _businessRules.AdminRoleRequired(userRole);

    int pageNumber = query.PageNumber < 1 ? 1 : query.PageNumber;
    int pageSize = query.PageSize < 1 ? 10 : Math.Min(query.PageSize, 50);

    var (items, totalCount) = await _userRepository.GetAdminPagedListAsync(
      filter: BuildAdminListFilter(query),
      sort: query.Sort,
      pageNumber: pageNumber,
      pageSize: pageSize,
      cancellationToken: cancellationToken);

    var pagedResponse = new PagedResponse<UserAdminListItemDto>(
      items,
      totalCount,
      pageNumber,
      pageSize);

    return new ReturnModel<PagedResponse<UserAdminListItemDto>>()
    {
      Success = true,
      Message = "Üye yönetim listesi başarılı bir şekilde getirildi.",
      Data = pagedResponse,
      StatusCode = 200
    };
  }

  public async Task<ReturnModel<UserAdminDetailDto>> GetAdminDetailAsync(
    Guid id,
    string userRole,
    CancellationToken cancellationToken = default)
  {
    _businessRules.AdminRoleRequired(userRole);

    UserAdminDetailDto? detail = await _userRepository.GetAdminDetailAsync(id, cancellationToken);

    if (detail == null)
    {
      throw new NotFoundException($"{id} numaralı kullanıcı bulunamadı.");
    }

    return new ReturnModel<UserAdminDetailDto>()
    {
      Success = true,
      Message = "Üye yönetim detayı başarılı bir şekilde getirildi.",
      Data = detail,
      StatusCode = 200
    };
  }

  public async Task<ReturnModel<NoData>> AdminUpdateAsync(
    Guid id,
    AdminUpdateUserRequest request,
    string userRole,
    CancellationToken cancellationToken = default)
  {
    _businessRules.AdminRoleRequired(userRole);

    var validationResult = await _adminUpdateValidator.ValidateAsync(request, cancellationToken);

    if (!validationResult.IsValid)
    {
      throw new ValidationException(validationResult.Errors);
    }

    await _businessRules.RoleMustExistAsync(request.RoleId, cancellationToken);

    User user = await _businessRules.GetUserIfExistAsync(
      id,
      include: query => query.Include(u => u.Role),
      enableTracking: true,
      cancellationToken: cancellationToken);

    await _businessRules.AdminCannotDemoteOrDeactivateAdminAsync(
      user,
      request.RoleId,
      request.IsActive,
      cancellationToken);

    string username = request.Username.Trim();
    _businessRules.UsernameCannotBeRestrictedWord(username);
    await _businessRules.UsernameMustBeUniqueAsync(username, id, cancellationToken);

    user.Username = username;
    user.Bio = string.IsNullOrWhiteSpace(request.Bio) ? null : request.Bio.Trim();
    user.DisplayTag = request.DisplayTag.Trim();
    user.RoleId = request.RoleId;
    user.IsActive = request.IsActive;

    if (!request.IsActive)
    {
      RevokeUserSessions(user);
    }

    if (request.ClearProfileImage)
    {
      FileHelper.DeleteImageFromDisk(user.ProfileImageUrl);
      user.ProfileImageUrl = null;
    }

    _userRepository.Update(user);
    await _unitOfWork.SaveChangesAsync(cancellationToken);

    return new ReturnModel<NoData>()
    {
      Success = true,
      Message = "Üye bilgileri başarılı bir şekilde güncellendi.",
      StatusCode = 200
    };
  }

  public async Task<ReturnModel<NoData>> AdminSetActiveAsync(
    Guid id,
    AdminSetUserActiveRequest request,
    string userRole,
    CancellationToken cancellationToken = default)
  {
    _businessRules.AdminRoleRequired(userRole);

    User user = await _businessRules.GetUserIfExistAsync(
      id,
      include: query => query.Include(u => u.Role),
      enableTracking: true,
      cancellationToken: cancellationToken);

    await _businessRules.AdminCannotDemoteOrDeactivateAdminAsync(
      user,
      user.RoleId,
      request.IsActive,
      cancellationToken);

    user.IsActive = request.IsActive;

    if (!request.IsActive)
    {
      RevokeUserSessions(user);
    }

    _userRepository.Update(user);
    await _unitOfWork.SaveChangesAsync(cancellationToken);

    return new ReturnModel<NoData>()
    {
      Success = true,
      Message = request.IsActive
        ? "Üye hesabı başarıyla aktifleştirildi."
        : "Üye hesabı başarıyla pasife alındı.",
      StatusCode = 200
    };
  }

  public async Task<ReturnModel<NoData>> UpdateAsync(
    UpdateUserRequest request,
    Guid currentUserId,
    string userRole,
    CancellationToken cancellationToken = default)
  {
    var validationResult = await _updateValidator.ValidateAsync(request, cancellationToken);

    if (!validationResult.IsValid)
    {
      throw new ValidationException(validationResult.Errors);
    }

    User user = await _businessRules.GetUserIfExistAsync(currentUserId, enableTracking: true, cancellationToken: cancellationToken);

    user.ProfileImageUrl = await FileHelper.ReplaceImageOnDisk(
      request.ImageFile,
      user.ProfileImageUrl,
      "profiles",
      user.Username,
      cancellationToken);

    _mapper.UpdateEntityFromRequest(request, user);
    user.DisplayTag = user.DisplayTag!.Trim();

    _userRepository.Update(user);
    await _unitOfWork.SaveChangesAsync(cancellationToken);

    return new ReturnModel<NoData>()
    {
      Success = true,
      Message = "Profil bilgileriniz başarılı bir şekilde güncellendi.",
      StatusCode = 200
    };
  }

  public async Task<ReturnModel<NoData>> ChangePasswordAsync(
    ChangePasswordRequest request,
    Guid currentUserId,
    CancellationToken cancellationToken = default)
  {
    var validationResult = await _changePasswordValidator.ValidateAsync(request, cancellationToken);

    if (!validationResult.IsValid)
    {
      throw new ValidationException(validationResult.Errors);
    }

    User user = await _businessRules.GetUserIfExistAsync(currentUserId, enableTracking: true, cancellationToken: cancellationToken);

    _businessRules.PasswordMustMatch(request.CurrentPassword, user.PasswordHash, user.PasswordKey);

    HashingHelper.CreatePasswordHash(request.NewPassword, out string hash, out string key);
    user.PasswordHash = hash;
    user.PasswordKey = key;

    _userRepository.Update(user);
    await _unitOfWork.SaveChangesAsync(cancellationToken);

    return new ReturnModel<NoData>()
    {
      Success = true,
      Message = "Şifreniz başarılı bir şekilde değiştirildi.",
      StatusCode = 200
    };
  }

  public async Task<ReturnModel<NoData>> RemoveAsync(
    Guid id,
    Guid currentUserId,
    string userRole,
    CancellationToken cancellationToken = default)
  {
    _businessRules.UserMustBeOwnerOrAdmin(id, currentUserId, userRole);

    User user = await _businessRules.GetUserIfExistAsync(id, enableTracking: true, cancellationToken: cancellationToken);

    await _businessRules.CannotDeleteLastAdminAsync(user, cancellationToken);

    _userRepository.Delete(user);
    await _unitOfWork.SaveChangesAsync(cancellationToken);

    return new ReturnModel<NoData>()
    {
      Success = true,
      Message = "Kullanıcı hesabı başarılı bir şekilde silindi.",
      StatusCode = 200
    };
  }

  public async Task<ReturnModel<UserFollowResponseDto>> FollowAsync(
    Guid targetUserId,
    Guid currentUserId,
    CancellationToken cancellationToken = default)
  {
    _businessRules.CannotFollowSelf(currentUserId, targetUserId);
    await _businessRules.UserMustBeActiveAsync(targetUserId, cancellationToken);

    bool alreadyFollowing = await _unitOfWork.ExecuteInTransactionWithUniqueRetryAsync(async ct =>
    {
      bool isFollowing = await _userFollowRepository.AnyAsync(
        f => f.FollowerId == currentUserId && f.FollowingId == targetUserId,
        ct);

      if (isFollowing)
      {
        return true;
      }

      await _userFollowRepository.AddAsync(
        new UserFollow
        {
          FollowerId = currentUserId,
          FollowingId = targetUserId
        },
        ct);

      await _unitOfWork.SaveChangesAsync(ct);
      return false;
    }, cancellationToken);

    int followerCount = await _userFollowRepository.Query(enableTracking: false)
      .CountAsync(f => f.FollowingId == targetUserId, cancellationToken);

    return new ReturnModel<UserFollowResponseDto>()
    {
      Success = true,
      Message = alreadyFollowing
        ? "Bu kullanıcıyı zaten takip ediyorsunuz."
        : "Kullanıcı başarılı bir şekilde takip edildi.",
      Data = new UserFollowResponseDto(targetUserId, followerCount, true),
      StatusCode = 200
    };
  }

  public async Task<ReturnModel<UserFollowResponseDto>> UnfollowAsync(
    Guid targetUserId,
    Guid currentUserId,
    CancellationToken cancellationToken = default)
  {
    _businessRules.CannotFollowSelf(currentUserId, targetUserId);
    await _businessRules.UserMustBeActiveAsync(targetUserId, cancellationToken);

    UserFollow? existing = await _userFollowRepository.GetAsync(
      predicate: f => f.FollowerId == currentUserId && f.FollowingId == targetUserId,
      enableTracking: true,
      cancellationToken: cancellationToken);

    if (existing != null)
    {
      _userFollowRepository.Delete(existing);
      await _unitOfWork.SaveChangesAsync(cancellationToken);
    }

    int followerCount = await _userFollowRepository.Query(enableTracking: false)
      .CountAsync(f => f.FollowingId == targetUserId, cancellationToken);

    return new ReturnModel<UserFollowResponseDto>()
    {
      Success = true,
      Message = existing == null
        ? "Bu kullanıcıyı zaten takip etmiyorsunuz."
        : "Takip başarıyla bırakıldı.",
      Data = new UserFollowResponseDto(targetUserId, followerCount, false),
      StatusCode = 200
    };
  }

  private async Task PopulateFollowFieldsAsync(
    UserResponseDto response,
    Guid currentUserId,
    CancellationToken cancellationToken)
  {
    response.FollowerCount = await _userFollowRepository.Query(enableTracking: false)
      .CountAsync(f => f.FollowingId == response.Id, cancellationToken);

    response.FollowingCount = await _userFollowRepository.Query(enableTracking: false)
      .CountAsync(f => f.FollowerId == response.Id, cancellationToken);

    if (currentUserId != response.Id)
    {
      response.IsFollowedByCurrentUser = await _userFollowRepository.AnyAsync(
        f => f.FollowerId == currentUserId && f.FollowingId == response.Id,
        cancellationToken);
    }
    else
    {
      response.IsFollowedByCurrentUser = null;
    }
  }

  private static void RevokeUserSessions(User user)
  {
    user.RefreshToken = null;
    user.RefreshTokenExpiration = null;
    user.PasswordResetToken = null;
    user.PasswordResetTokenExpiration = null;
  }

  private static Expression<Func<User, bool>> BuildAdminListFilter(
    UserAdminListQueryRequest query)
  {
    string? search = query.Search?.Trim();
    int? roleId = query.RoleId;
    bool? isActive = query.IsActive;

    return user =>
      (!roleId.HasValue || user.RoleId == roleId.Value) &&
      (!isActive.HasValue || user.IsActive == isActive.Value) &&
      (string.IsNullOrEmpty(search) ||
       user.Username.Contains(search) ||
       user.Email.Contains(search) ||
       user.Id.ToString().Contains(search));
  }
}
