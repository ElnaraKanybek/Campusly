// Photo manager for the Edit listing page: checks files before uploading, shows upload progress, and lets the
// seller reorder (drag or arrow buttons) and delete. It talks to this site's own handlers; the API token stays on the server.
(function () {
    var root = document.getElementById("photo-manager");
    if (!root || root.dataset.unavailable === "true") {
        return;
    }

    var list = root.querySelector("[data-photo-list]");
    var errorBox = root.querySelector("[data-photo-error]");
    var addLabel = root.querySelector("[data-photo-add]");
    var input = addLabel.querySelector("input[type=file]");
    var token = root.querySelector("input[name=__RequestVerificationToken]").value;
    var config = {
        uploadUrl: root.dataset.uploadUrl,
        reorderUrl: root.dataset.reorderUrl,
        deleteUrl: root.dataset.deleteUrl,
        maxPhotos: parseInt(root.dataset.maxPhotos, 10),
        maxBytes: parseInt(root.dataset.maxBytes, 10),
        allowedTypes: root.dataset.allowedTypes.split(",")
    };

    function photoItems() {
        return Array.prototype.slice.call(list.querySelectorAll("li[data-photo-id]"));
    }

    function photoIds() {
        return photoItems().map(function (li) { return li.dataset.photoId; });
    }

    // The order the server last confirmed. A failed save puts the photos back to this, whatever was dragged since.
    var confirmedOrder = photoIds();

    // Returns a message when the file must not be uploaded, otherwise null. "count" includes photos still waiting to upload.
    function checkFile(file, count) {
        if (config.allowedTypes.indexOf(file.type) < 0) {
            return "is not a JPEG, PNG or WebP image.";
        }
        if (file.size === 0) {
            return "is empty.";
        }
        if (file.size > config.maxBytes) {
            return "is larger than " + Math.floor(config.maxBytes / (1024 * 1024)) + " MB.";
        }
        if (count >= config.maxPhotos) {
            return "cannot be added: a listing can have at most " + config.maxPhotos + " photos.";
        }
        return null;
    }

    function showError(message) {
        errorBox.textContent = message || "";
        errorBox.hidden = !message;
    }

    function signIn(body) {
        window.location.href = body && body.signInUrl ? body.signInUrl : "/signin";
    }

    function parse(text) {
        try { return JSON.parse(text); } catch (e) { return {}; }
    }

    // Restores the confirmed order; photos added since (not yet in it) follow, and uploads in progress stay last.
    function applyOrder(ids) {
        var byId = {};
        photoItems().forEach(function (li) { byId[li.dataset.photoId] = li; });
        ids.forEach(function (id) { if (byId[id]) { list.appendChild(byId[id]); delete byId[id]; } });
        Object.keys(byId).forEach(function (id) { list.appendChild(byId[id]); });
        Array.prototype.forEach.call(list.querySelectorAll("li.uploading"), function (li) { list.appendChild(li); });
    }

    function renderControls(li) {
        var controls = li.querySelector("[data-photo-controls]");
        controls.hidden = false;
        controls.textContent = "";
        [["←", "Move left", -1], ["→", "Move right", 1]].forEach(function (b) {
            var button = document.createElement("button");
            button.type = "button";
            button.textContent = b[0];
            button.setAttribute("aria-label", b[1] + ": " + li.querySelector(".photo-name").textContent);
            button.addEventListener("click", function () { move(li, b[2]); });
            controls.appendChild(button);
        });
        var del = document.createElement("button");
        del.type = "button";
        del.textContent = "Delete";
        del.addEventListener("click", function () { remove(li); });
        controls.appendChild(del);
        li.draggable = true;
    }

    function addPhoto(photo) {
        var li = document.createElement("li");
        li.className = "photo";
        li.dataset.photoId = photo.id;
        var img = document.createElement("img");
        img.src = photo.url;
        img.alt = photo.name;
        var name = document.createElement("span");
        name.className = "photo-name";
        name.textContent = photo.name;
        var controls = document.createElement("span");
        controls.setAttribute("data-photo-controls", "");
        li.appendChild(img);
        li.appendChild(name);
        li.appendChild(controls);
        list.appendChild(li);
        renderControls(li);
        confirmedOrder.push(photo.id);
        return li;
    }

    function post(url, options) {
        options.method = "POST";
        options.headers = Object.assign({ "RequestVerificationToken": token, "X-Requested-With": "XMLHttpRequest" }, options.headers || {});
        return fetch(url, options).then(function (response) {
            return response.text().then(function (text) { return { status: response.status, body: parse(text) }; });
        });
    }

    function failure(result, fallback) {
        if (result.status === 401) {
            signIn(result.body);
            return;
        }
        showError(result.body && result.body.error ? result.body.error : fallback);
    }

    // Saves go one after another, each sending the order as it is when its turn comes, so answers cannot arrive out of order.
    var saving = Promise.resolve();
    function saveOrder() {
        saving = saving.then(function () {
            var ids = photoIds();
            if (ids.join() === confirmedOrder.join()) {
                return;
            }
            return post(config.reorderUrl, { headers: { "Content-Type": "application/json" }, body: JSON.stringify({ orderedIds: ids }) })
                .then(function (result) {
                    if (result.status === 200) {
                        confirmedOrder = ids;
                        showError("");
                        return;
                    }
                    applyOrder(confirmedOrder);
                    failure(result, "The order could not be saved.");
                })
                .catch(function () {
                    applyOrder(confirmedOrder);
                    showError("The order could not be saved. Check your connection and try again.");
                });
        });
        return saving;
    }

    function move(li, direction) {
        var sibling = direction < 0 ? li.previousElementSibling : li.nextElementSibling;
        if (!sibling || !sibling.dataset.photoId) {
            return;
        }
        if (direction < 0) { list.insertBefore(li, sibling); } else { list.insertBefore(sibling, li); }
        saveOrder();
    }

    function remove(li) {
        if (!window.confirm("Delete this photo?")) {
            return;
        }
        var id = li.dataset.photoId;
        post(config.deleteUrl + "&photoId=" + encodeURIComponent(id), {}).then(function (result) {
            if (result.status === 200) {
                li.remove();
                confirmedOrder = confirmedOrder.filter(function (x) { return x !== id; });
                showError("");
            } else {
                failure(result, "The photo could not be deleted.");
            }
        }).catch(function () { showError("The photo could not be deleted. Check your connection and try again."); });
    }

    // Drag and drop: the dragged photo moves as the pointer passes over the others; the order is saved once, when it is dropped.
    var dragging = null;
    list.addEventListener("dragstart", function (e) {
        var item = e.target.closest ? e.target.closest("li[data-photo-id]") : null;
        if (!item) {
            return;
        }
        dragging = item;
        if (e.dataTransfer) { e.dataTransfer.effectAllowed = "move"; e.dataTransfer.setData("text/plain", item.dataset.photoId); }
    });
    list.addEventListener("dragover", function (e) {
        if (!dragging) {
            return;
        }
        e.preventDefault();
        if (e.dataTransfer) { e.dataTransfer.dropEffect = "move"; }
        var over = e.target.closest ? e.target.closest("li[data-photo-id]") : null;
        if (!over || over === dragging) {
            return;
        }
        var box = over.getBoundingClientRect();
        var after = e.clientX > box.left + box.width / 2;
        list.insertBefore(dragging, after ? over.nextElementSibling : over);
    });
    list.addEventListener("drop", function (e) { e.preventDefault(); });
    list.addEventListener("dragend", function (e) {
        if (!dragging) {
            return;
        }
        dragging = null;
        // Escape, or letting go outside the list, cancels the drag: put the photos back instead of saving.
        if (e.dataTransfer && e.dataTransfer.dropEffect === "none") {
            applyOrder(confirmedOrder);
            return;
        }
        saveOrder();
    });

    // One queue for every pick, so photos upload strictly one at a time and queued files count toward the cap.
    var queue = [];
    var draining = false;

    function upload(file) {
        return new Promise(function (resolve) {
            var item = document.createElement("li");
            item.className = "photo uploading";
            var label = document.createElement("span");
            label.className = "photo-name";
            label.textContent = file.name;
            var bar = document.createElement("progress");
            bar.max = 100;
            bar.value = 0;
            item.appendChild(label);
            item.appendChild(bar);
            list.appendChild(item);

            var xhr = new XMLHttpRequest();
            xhr.open("POST", config.uploadUrl);
            xhr.setRequestHeader("RequestVerificationToken", token);
            xhr.setRequestHeader("X-Requested-With", "XMLHttpRequest");
            xhr.upload.onprogress = function (e) {
                if (e.lengthComputable) { bar.value = Math.round((e.loaded / e.total) * 100); }
            };
            xhr.onload = function () {
                item.remove();
                var body = parse(xhr.responseText);
                if (xhr.status === 200 && body.item) {
                    addPhoto(body.item);
                } else if (xhr.status === 401) {
                    queue = [];
                    signIn(body);
                } else if (xhr.status === 413) {
                    showError(file.name + " is too large to upload.");
                } else {
                    showError(file.name + ": " + (body.error || "it could not be uploaded."));
                }
                resolve();
            };
            xhr.onerror = function () {
                item.remove();
                showError(file.name + " could not be uploaded. Check your connection and try again.");
                resolve();
            };
            var form = new FormData();
            form.append("file", file, file.name);
            xhr.send(form);
        });
    }

    function drain() {
        if (draining) {
            return;
        }
        draining = true;
        var next = function () {
            var file = queue.shift();
            if (!file) {
                draining = false;
                return;
            }
            upload(file).then(next);
        };
        next();
    }

    input.addEventListener("change", function () {
        var files = Array.prototype.slice.call(input.files);
        input.value = "";
        showError("");
        var problems = [];
        var count = photoItems().length + list.querySelectorAll("li.uploading").length + queue.length;
        files.forEach(function (file) {
            var problem = checkFile(file, count);
            if (problem) {
                problems.push(file.name + " " + problem);
            } else {
                queue.push(file);
                count += 1;
            }
        });
        if (problems.length) {
            showError(problems.join(" "));
        }
        drain();
    });

    // Everything that needs a script appears only once the script is running.
    photoItems().forEach(renderControls);
    addLabel.hidden = false;
})();
