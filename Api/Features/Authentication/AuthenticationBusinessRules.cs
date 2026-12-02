using Api.Core.Exceptions;
using Api.Core.Security;
using Api.Features.Users;

namespace Api.Features.Authentication;

public class AuthenticationBusinessRules
{
  public void UserCredentialsMustMatch(User? user, string password)
  {
    if (user == null || !HashingHelper.VerifyPasswordHash(password, user.PasswordHash, user.PasswordKey))
    {
      throw new BusinessException("E-posta veya şifre hatalı.");
    }

    if (!user.IsActive)
    {
      throw new BusinessException("Hesabınız pasif durumdadır. Lütfen yönetici ile iletişime geçin.");
    }
  }

  public void UserEmailMustBeConfirmed(User? user)
  {
    if (user != null && !user.EmailConfirmed)
    {
      throw new ForbiddenException(
        "E-posta adresiniz henüz doğrulanmadı. Gelen kutunuzdaki bağlantıyı kullanın veya doğrulama e-postasını yeniden gönderin.");
    }
  }

  public void RefreshTokenMustBeValid(User? user)
  {
    if (user == null || user.RefreshTokenExpiration < DateTimeOffset.UtcNow)
    {
      throw new AuthorizationException("Oturum süreniz dolmuş. Lütfen tekrar giriş yapın.");
    }

    if (!user.IsActive)
    {
      throw new AuthorizationException("Hesabınız pasif durumdadır. Lütfen yönetici ile iletişime geçin.");
    }

    if (!user.EmailConfirmed)
    {
      throw new AuthorizationException("E-posta adresiniz doğrulanmadığı için oturum yenilenemedi. Lütfen e-postanızı doğrulayın.");
    }
  }

  public void RefreshTokenUserMustExist(User? user)
  {
    if (user == null)
    {
      throw new NotFoundException("Oturum bilgisi bulunamadı.");
    }
  }
}
