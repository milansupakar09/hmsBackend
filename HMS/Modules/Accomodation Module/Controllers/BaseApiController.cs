using HMS.Services;
using Microsoft.AspNetCore.Mvc;

namespace HMS.Controllers
{
    [ApiController]
    [Route("[controller]")]
    public class BaseApiController : ControllerBase
    {
       

        private readonly ILogger<BaseApiController> _logger;
        private readonly IDbContextService _dbContextService;    

        public BaseApiController(ILogger<BaseApiController> logger, IDbContextService dbContextService)
        {
            _logger = logger;
            _dbContextService = dbContextService;
        }

        
    }
}
