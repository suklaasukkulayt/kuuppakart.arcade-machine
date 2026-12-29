mergeInto(LibraryManager.library, {
    KuuppaKartGetMonthDay: function () {
        var now = new Date();
        return (now.getMonth() + 1) * 100 + now.getDate();
    }
});
