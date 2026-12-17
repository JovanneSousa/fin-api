namespace Fin.Application.DTOs
{
    public record PagedResultDTO<T>
    {
        public IEnumerable<T> Items { get; init; } = Enumerable.Empty<T>();
        public int Page { get; init; }
        public int PageSize { get; init; }
        public int TotalCount { get; init; }
        public int TotalPages => PageSize > 0
            ? (int)Math.Ceiling(TotalCount / (double)PageSize)
            : 0;
    }
}
