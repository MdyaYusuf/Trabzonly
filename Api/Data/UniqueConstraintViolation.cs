using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace Api.Data;

public static class UniqueConstraintViolation
{
  private const int UniqueIndexViolationNumber = 2601;
  private const int UniqueConstraintViolationNumber = 2627;

  public static bool IsMatch(DbUpdateException exception)
  {
    if (exception.InnerException is not SqlException sqlException)
    {
      return false;
    }

    return sqlException.Number == UniqueIndexViolationNumber ||
      sqlException.Number == UniqueConstraintViolationNumber;
  }
}
