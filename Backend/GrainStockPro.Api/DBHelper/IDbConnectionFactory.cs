using System.Data;

namespace GrainStockPro.Api.DBHelper;

public interface IDbConnectionFactory
{
    IDbConnection CreateConnection();
}
