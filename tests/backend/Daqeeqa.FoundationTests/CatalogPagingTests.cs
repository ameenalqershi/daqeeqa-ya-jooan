using Daqeeqa.Application.Catalog;

namespace Daqeeqa.FoundationTests;
public sealed class CatalogPagingTests
{
    [Theory]
    [InlineData(0,1,true)]
    [InlineData(100000,100,true)]
    [InlineData(-1,20,false)]
    [InlineData(100001,20,false)]
    [InlineData(0,0,false)]
    [InlineData(0,101,false)]
    public void PagingBounds(int offset,int size,bool valid)
        =>Assert.Equal(valid,CatalogPaging.IsValid(offset,size));

    [Fact]
    public void ExtraRowIsNotReturnedButSignalsMore()
    {
        var page=CatalogPaging.Slice<int>([1,2,3],4,2);
        Assert.Equal(new[]{1,2},page.Items);
        Assert.Equal(4,page.Offset);
        Assert.True(page.HasMore);
        Assert.False(CatalogPaging.Slice<int>([1],6,2).HasMore);
        Assert.Empty(CatalogPaging.Slice<int>([],100,2).Items);
    }
}
