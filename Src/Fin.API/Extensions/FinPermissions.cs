namespace Fin.API.Extensions;

public static class FinPermissions
{
    public static class Transactions
    {
        public const string Read = "FIN:TRN_LER";
        public const string Create = "FIN:TRN_CRIAR";
        public const string Edit = "FIN:TRN_EDITAR";
        public const string Delete = "FIN:TRN_EXCLUIR";
    }

    public static class Categories
    {
        public const string Read = "FIN:CTG_LER";
        public const string Create = "FIN:CTG_CRIAR";
        public const string Edit = "FIN:CTG_EDITAR";
        public const string Delete = "FIN:CTG_EXCLUIR";
    }
}
