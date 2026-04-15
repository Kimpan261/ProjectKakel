namespace ProjectKakel.Services;

    public interface IStoredProcedureService
    {
        Task ExecuteStoredProcedureAsync(string storedProcedureName);

}
