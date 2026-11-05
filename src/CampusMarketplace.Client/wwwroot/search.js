// Submits the search form shortly after the visitor stops typing, and straight away when a choice changes.
// The form also works without this script through its Search button.
(function () {
    var form = document.getElementById("search-form");
    if (!form) {
        return;
    }

    var timer;
    var keyword = form.querySelector("[data-debounce]");
    var priceInputs = form.querySelectorAll('input[name="minPrice"], input[name="maxPrice"]');
    var submit = function () {
        clearTimeout(timer);
        form.requestSubmit();
    };

    if (keyword) {
        var delay = parseInt(keyword.getAttribute("data-debounce"), 10) || 400;
        keyword.addEventListener("input", function () {
            clearTimeout(timer);
            timer = setTimeout(submit, delay);
        });
    }

    form.querySelectorAll("select").forEach(function (select) {
        select.addEventListener("change", submit);
    });

    priceInputs.forEach(function (input) {
        input.addEventListener("change", submit);
        input.addEventListener("input", function () {
            clearTimeout(timer);
            timer = setTimeout(submit, 250);
        });
    });
})();
