namespace ProjectKakel.Service
{
    public interface IStoredProcedureService
    {
        Task ExecuteStoredProcedureAsync(string storedProcedureName);

    }
}
